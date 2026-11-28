import React from 'react';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { apiClient } from '@/lib/api/client';
import type { AcademyBrandingDto, ModalityDto, StudentDetailDto } from '@/lib/api/types';
import { I18nProvider } from '@/lib/i18n';
import { TenantThemeProvider } from '@/lib/theme/TenantThemeProvider';
import { PublicEnrollmentForm } from './PublicEnrollmentForm';

const MOCK_BRANDING: AcademyBrandingDto = {
  id: 'acad-1',
  name: 'CT Michael Queixo JJ',
  slug: 'ct-michael-queixo',
  addressDisplay: 'Alameda São Boa Ventura, 19, Fonseca, Niterói/RJ',
  logoUrl: null,
  iconUrl: null,
  watermarkUrl: null,
  bannerUrl: null,
  primaryColor: '#B91C1C',
  secondaryColor: '#1E293B',
};

const MOCK_MODALITIES: ModalityDto[] = [
  { id: 'mod-jj-1', name: 'Jiu-Jitsu', isActive: true },
  { id: 'mod-mt-2', name: 'Muay Thai', isActive: true },
  { id: 'mod-boxe-3', name: 'Boxe', isActive: true },
];

const SAMPLE_SIGNATURE_DATA_URL =
  'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=';

function renderEnrollmentForm(slug = 'ct-michael-queixo') {
  return render(
    <I18nProvider>
      <TenantThemeProvider>
        <PublicEnrollmentForm slug={slug} />
      </TenantThemeProvider>
    </I18nProvider>
  );
}

describe('PublicEnrollmentForm', () => {
  beforeEach(() => {
    vi.spyOn(apiClient, 'get').mockImplementation(async (path: string) => {
      if (path.endsWith('/modalities')) {
        return MOCK_MODALITIES;
      }
      return MOCK_BRANDING;
    });

    // Mock 2D canvas context & PNG export in jsdom
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({
      beginPath: vi.fn(),
      moveTo: vi.fn(),
      lineTo: vi.fn(),
      stroke: vi.fn(),
      clearRect: vi.fn(),
      strokeStyle: '#111827',
      lineWidth: 2,
      lineCap: 'round',
      lineJoin: 'round',
    } as unknown as CanvasRenderingContext2D);

    vi.spyOn(HTMLCanvasElement.prototype, 'toDataURL').mockReturnValue(SAMPLE_SIGNATURE_DATA_URL);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    if (typeof window.localStorage?.clear === 'function') {
      window.localStorage.clear();
    }
  });

  it('ShowsGuardianFields_WhenStudentIsUnder18_AndBlocksAdvancingWithoutGuardian', async () => {
    renderEnrollmentForm();

    await waitFor(() => {
      expect(screen.getByText('CT Michael Queixo JJ')).toBeInTheDocument();
    });

    // Step 1: Fill student name and a minor birth date (10 years ago)
    const minorYear = new Date().getFullYear() - 10;
    fireEvent.change(screen.getByLabelText(/Nome Completo/i), {
      target: { value: 'Lucas Menor' },
    });
    fireEvent.change(screen.getByLabelText(/Data de Nascimento/i), {
      target: { value: `${minorYear}-05-15` },
    });

    fireEvent.click(screen.getByRole('button', { name: 'Avançar' }));

    // Step 2: Guardian fields and verbatim minor declaration appear
    expect(screen.getByText(/Declaração para Menores de Idade/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/Nome Completo do Responsável/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/RG do Responsável/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/CPF do Responsável/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/E-mail do Responsável/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/WhatsApp do Responsável/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/Senha de acesso do Responsável/i)).toBeInTheDocument();

    // Trying to advance without filling guardian fields must be blocked
    fireEvent.click(screen.getByRole('button', { name: 'Avançar' }));

    expect(
      screen.getByText(/Preencha todos os dados obrigatórios do responsável legal/i)
    ).toBeInTheDocument();
    // Still on Step 2 (PAR-Q heading not rendered)
    expect(screen.queryByText(/Questionário de Prontidão para Atividade Física/i)).not.toBeInTheDocument();
  });

  it('DisplaysLei6765MedicalCertificateAlert_WhenAnyParqQuestionIsYes', async () => {
    renderEnrollmentForm();

    await waitFor(() => {
      expect(screen.getByText('CT Michael Queixo JJ')).toBeInTheDocument();
    });

    // Step 1: Adult student
    fireEvent.change(screen.getByLabelText(/Nome Completo/i), {
      target: { value: 'Carlos Adulto' },
    });
    fireEvent.change(screen.getByLabelText(/Data de Nascimento/i), {
      target: { value: '1992-08-20' },
    });

    fireEvent.click(screen.getByRole('button', { name: 'Avançar' }));

    // Step 2: Adult message shown, advance directly to Step 3
    expect(
      screen.getByText(/Aluno maior de 18 anos — responsável legal não necessário/i)
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Avançar' }));

    // Step 3: PAR-Q — initially all answers are NÃO so no medical alert
    expect(screen.queryByTestId('parq-medical-certificate-alert')).not.toBeInTheDocument();

    const q1Group = screen.getByRole('radiogroup', {
      name: /1\. Algum médico já disse/i,
    });
    const q1Yes = within(q1Group).getByLabelText('SIM');
    const q1No = within(q1Group).getByLabelText('NÃO');

    // Toggle Q1 to SIM -> Lei RJ 6765/2014 medical certificate warning alert renders
    fireEvent.click(q1Yes);
    const alert = screen.getByTestId('parq-medical-certificate-alert');
    expect(alert).toBeInTheDocument();
    expect(alert).toHaveTextContent(/6765\/2014/i);
    expect(alert).toHaveTextContent(/atestado médico/i);

    // Toggle Q1 back to NÃO -> alert disappears
    fireEvent.click(q1No);
    expect(screen.queryByTestId('parq-medical-certificate-alert')).not.toBeInTheDocument();
  });

  it('SubmitsCompleteEnrollmentPayload_AndShowsSuccessConfirmation', async () => {
    const mockResponse: Partial<StudentDetailDto> = {
      id: 'stu-123',
      academyId: 'acad-1',
      fullName: 'Marina Silva',
      medicalCertificateStatus: 'PendingUpload',
      status: 'Active',
    };

    const postSpy = vi
      .spyOn(apiClient, 'post')
      .mockResolvedValue(mockResponse as StudentDetailDto);

    renderEnrollmentForm('ct-michael-queixo');

    await waitFor(() => {
      expect(screen.getByText('CT Michael Queixo JJ')).toBeInTheDocument();
    });

    // Step 1: Fill adult student details, modality, and city
    fireEvent.change(screen.getByLabelText(/Nome Completo/i), {
      target: { value: 'Marina Silva' },
    });
    fireEvent.change(screen.getByLabelText(/Data de Nascimento/i), {
      target: { value: '1995-03-10' },
    });
    fireEvent.change(screen.getByLabelText(/E-mail/i), {
      target: { value: 'marina@example.com' },
    });
    fireEvent.change(screen.getByLabelText(/Telefone \/ WhatsApp/i), {
      target: { value: '(21) 98888-7777' },
    });
    fireEvent.change(screen.getByLabelText(/Senha de acesso ao Portal/i), {
      target: { value: 'SenhaForte!123' },
    });
    fireEvent.change(screen.getByLabelText(/Cidade/i), {
      target: { value: 'Niterói' },
    });
    fireEvent.change(screen.getByLabelText(/Estado \(UF\)/i), {
      target: { value: 'RJ' },
    });
    fireEvent.click(screen.getByLabelText('Jiu-Jitsu'));
    fireEvent.click(screen.getByLabelText('Muay Thai'));

    // Advance Step 1 -> Step 2
    fireEvent.click(screen.getByRole('button', { name: 'Avançar' }));

    // Advance Step 2 (Adult) -> Step 3 (PAR-Q)
    fireEvent.click(screen.getByRole('button', { name: 'Avançar' }));

    // Step 3: Toggle Q2 to SIM
    const q2Group = screen.getByRole('radiogroup', {
      name: /2\. Você sente dores no peito/i,
    });
    fireEvent.click(within(q2Group).getByLabelText('SIM'));

    // Advance Step 3 -> Step 4 (Waiver, LGPD & Signature)
    fireEvent.click(screen.getByRole('button', { name: 'Avançar' }));

    // Step 4: Verify verbatim Lei 6765/2014 text is rendered
    expect(screen.getByText(/LEI Nº 6765 DE 05 DE MAIO DE 2014/i)).toBeInTheDocument();

    // Check Waiver and LGPD checkboxes
    fireEvent.click(screen.getByLabelText(/Li e aceito integralmente o Termo de Responsabilidade/i));
    fireEvent.click(screen.getByLabelText(/Autorizo o tratamento dos meus dados pessoais/i));

    // Draw signature on student canvas
    const studentCanvas = screen.getByLabelText(/Assinatura do aluno\(a\)/i);
    fireEvent.pointerDown(studentCanvas, { clientX: 20, clientY: 20, pointerId: 1 });
    fireEvent.pointerMove(studentCanvas, { clientX: 80, clientY: 40, pointerId: 1 });
    fireEvent.pointerUp(studentCanvas, { clientX: 80, clientY: 40, pointerId: 1 });

    // Submit enrollment
    fireEvent.click(screen.getByRole('button', { name: 'Concluir Matrícula' }));

    await waitFor(() => {
      expect(screen.getByText('Matrícula realizada com sucesso!')).toBeInTheDocument();
    });

    expect(postSpy).toHaveBeenCalledTimes(1);
    const [endpoint, payload, options] = postSpy.mock.calls[0];
    expect(endpoint).toBe('/api/public/academies/ct-michael-queixo/enroll');
    expect(options).toEqual({ authenticated: false });
    expect(payload).toMatchObject({
      fullName: 'Marina Silva',
      birthDate: '1995-03-10',
      sex: 'M',
      email: 'marina@example.com',
      planType: 'Mensal',
      paymentMethod: 'Pix',
      modalityIds: ['mod-jj-1', 'mod-mt-2'],
      otherModalityName: null,
      legacyPaperSigned: false,
      waiverAccepted: true,
      lgpdConsentAccepted: true,
      lgpdConsentVersion: '1.0',
      waiverStudentSignatureBase64: SAMPLE_SIGNATURE_DATA_URL,
      waiverGuardianSignatureBase64: null,
      parq: {
        q1HeartBp: false,
        q2ChestPain: true,
        q3Dizziness: false,
        q4BoneJoint: false,
        q5ContinuousMedication: false,
        q6HeartBpTreatment: false,
        q7SurgeryOrTreatment: false,
        q8OtherReason: false,
        location: 'Niterói / RJ',
      },
    });

    // Success state shows medical certificate reminder and Login button
    expect(screen.getByTestId('success-medical-cert-reminder')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ir para o Login' })).toHaveAttribute('href', '/login');
  });
});
