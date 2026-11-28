import React from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { apiClient } from '@/lib/api/client';
import type { MemberProfileDto } from '@/lib/api/types';
import { I18nProvider } from '@/lib/i18n';
import { TenantThemeProvider } from '@/lib/theme/TenantThemeProvider';
import { MemberPortal } from './MemberPortal';

vi.mock('@/lib/auth/AuthContext', () => ({
  useAuth: () => ({
    user: {
      id: 'user-guardian-1',
      academyId: 'acad-1',
      email: 'responsavel@dojo.test',
      cpf: '12345678900',
      role: 'Member',
    },
    isLoading: false,
    isAuthenticated: true,
    academySlug: 'ct-michael-queixo',
    login: vi.fn(),
    logout: vi.fn(),
    refreshCurrentUser: vi.fn(),
    getRoleHomePath: () => '/portal',
  }),
}));

const ADULT_PROFILE: MemberProfileDto = {
  id: 'student-adult-1',
  academyId: 'acad-1',
  userId: 'user-guardian-1',
  guardianUserId: null,
  fullName: 'Marcos Silva',
  cpf: '12345678900',
  birthDate: '1988-04-10',
  sex: 'M',
  avatarUrl: null,
  resolvedAvatarUrl: 'avatar-adult-m',
  addressJson: null,
  email: 'responsavel@dojo.test',
  phone: '21999990000',
  enrollmentDate: '2026-01-10',
  planType: 'Mensal',
  paymentMethod: 'Pix',
  otherModalityName: null,
  status: 'Active',
  medicalCertificateStatus: 'NotRequired',
  medicalCertificateUrl: null,
  medicalCertificateValidUntil: null,
  legacyPaperSigned: false,
  waiverAcceptedAtUtc: '2026-01-10T10:00:00Z',
  waiverIp: '127.0.0.1',
  waiverStudentSignatureUrl: null,
  waiverGuardianSignatureUrl: null,
  lgpdConsentAcceptedAtUtc: '2026-01-10T10:00:00Z',
  lgpdConsentVersion: '1.0',
  latestParq: null,
  modalityIds: ['mod-1'],
  teacherIds: ['teacher-1'],
  modalities: [{ id: 'mod-1', name: 'Jiu-Jitsu' }],
  teachers: [{ id: 'teacher-1', fullName: 'Mestre Carlos', email: 'carlos@dojo.test' }],
  comorbidityFlags: [],
  isUpToDate: true,
  openInvoicesCount: 0,
  overdueInvoicesCount: 0,
  openInvoices: [],
  invoices: [
    {
      id: 'inv-paid-1',
      studentId: 'student-adult-1',
      subscriptionId: 'sub-1',
      externalChargeId: 'ext-1',
      amountCents: 18000,
      paidAmountCents: 18000,
      dueDate: '2026-10-10',
      status: 'Paid',
      boletoUrl: null,
      boletoBarcode: null,
      pixCopyPaste: null,
      paidAtUtc: '2026-10-09T12:00:00Z',
      manualPaymentMethod: null,
      canceledReason: null,
    },
  ],
};

const DEPENDENT_PROFILE: MemberProfileDto = {
  ...ADULT_PROFILE,
  id: 'student-minor-2',
  userId: null,
  guardianUserId: 'user-guardian-1',
  fullName: 'Lucas Silva',
  birthDate: '2016-06-15',
  resolvedAvatarUrl: 'avatar-kids-m',
  status: 'Inactive',
  teachers: [
    {
      id: 'teacher-2',
      fullName: 'Professor Rafael',
      email: 'rafael@dojo.test',
      phoneWhatsapp: '21988887777',
      modalities: [{ id: 'mod-1', name: 'Jiu-Jitsu' }],
    },
  ],
  isUpToDate: false,
  openInvoicesCount: 1,
  overdueInvoicesCount: 1,
  openInvoices: [
    {
      id: 'inv-open-2',
      studentId: 'student-minor-2',
      subscriptionId: 'sub-2',
      externalChargeId: 'ext-2',
      amountCents: 20000,
      paidAmountCents: null,
      dueDate: '2026-11-15',
      status: 'Overdue',
      boletoUrl: 'https://asaas.test/boleto/2',
      boletoBarcode: '23793.38128 60000.000003 00000.000400 1 84340000020000',
      pixCopyPaste: '00020126580014BR.GOV.BCB.PIX0136dependent-pix-code',
      paidAtUtc: null,
      manualPaymentMethod: null,
      canceledReason: null,
    },
  ],
  invoices: [
    {
      id: 'inv-open-2',
      studentId: 'student-minor-2',
      subscriptionId: 'sub-2',
      externalChargeId: 'ext-2',
      amountCents: 20000,
      paidAmountCents: null,
      dueDate: '2026-11-15',
      status: 'Overdue',
      boletoUrl: 'https://asaas.test/boleto/2',
      boletoBarcode: '23793.38128 60000.000003 00000.000400 1 84340000020000',
      pixCopyPaste: '00020126580014BR.GOV.BCB.PIX0136dependent-pix-code',
      paidAtUtc: null,
      manualPaymentMethod: null,
      canceledReason: null,
    },
  ],
};

function renderPortal() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <I18nProvider>
        <TenantThemeProvider>
          <MemberPortal />
        </TenantThemeProvider>
      </I18nProvider>
    </QueryClientProvider>
  );
}

describe('MemberPortal', () => {
  beforeEach(() => {
    vi.spyOn(apiClient, 'get').mockResolvedValue([ADULT_PROFILE, DEPENDENT_PROFILE]);
    Object.defineProperty(navigator, 'clipboard', {
      value: { writeText: vi.fn().mockResolvedValue(undefined) },
      configurable: true,
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('SwitchesBetweenGuardianSelfAndDependentProfiles_AndShowsOpenBoletoAndPix', async () => {
    renderPortal();

    await waitFor(() => {
      expect(screen.getByTestId('profile-chip-student-adult-1')).toBeInTheDocument();
    });

    expect(screen.getByText('Você')).toBeInTheDocument();
    expect(screen.getByText('Dependente')).toBeInTheDocument();
    expect(screen.getByText('Em dia')).toBeInTheDocument();

    // Switch to dependent profile
    fireEvent.click(screen.getByTestId('profile-chip-student-minor-2'));

    // Verifies BRL formatted open invoice and Pix/Boleto buttons
    await waitFor(() => {
      expect(screen.getAllByText(/R\$\s*200,00/).length).toBeGreaterThan(0);
    });

    const pixButton = screen.getByRole('button', { name: /Copiar Pix/i });
    expect(pixButton).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Abrir Boleto/i })).toHaveAttribute(
      'href',
      'https://asaas.test/boleto/2'
    );

    fireEvent.click(pixButton);
    await waitFor(() => {
      expect(navigator.clipboard.writeText).toHaveBeenCalledWith(
        '00020126580014BR.GOV.BCB.PIX0136dependent-pix-code'
      );
    });

    // Switch to Teachers tab and verify dependent's assigned teacher
    fireEvent.click(screen.getByRole('tab', { name: /Professor\(es\) Vinculado\(s\)/i }));
    expect(screen.getByText('Professor Rafael')).toBeInTheDocument();
  });

  it('DisablesLgpdDeletionWhenActive_AndAllowsDeletionWithConfirmationWhenInactive', async () => {
    const postSpy = vi.spyOn(apiClient, 'post').mockResolvedValue(undefined);
    renderPortal();

    await waitFor(() => {
      expect(screen.getByTestId('profile-chip-student-adult-1')).toBeInTheDocument();
    });

    // Open LGPD tab while Active profile is selected
    fireEvent.click(screen.getByRole('tab', { name: /Privacidade & LGPD/i }));

    const deleteButtonActive = screen.getByRole('button', {
      name: /Solicitar Exclusão da Matrícula \(LGPD\)/i,
    });
    expect(deleteButtonActive).toBeDisabled();

    // Switch to Inactive dependent profile
    fireEvent.click(screen.getByTestId('profile-chip-student-minor-2'));

    const deleteButtonInactive = screen.getByRole('button', {
      name: /Solicitar Exclusão da Matrícula \(LGPD\)/i,
    });
    expect(deleteButtonInactive).toBeEnabled();

    fireEvent.click(deleteButtonInactive);

    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: /Confirmar Exclusão/i }));

    await waitFor(() => {
      expect(postSpy).toHaveBeenCalledWith('/api/lgpd/students/student-minor-2/delete');
    });
  });
});
