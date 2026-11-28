import React from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { apiClient } from '@/lib/api/client';
import type { ComorbidityFlagDto, StudentDetailDto } from '@/lib/api/types';
import { I18nProvider } from '@/lib/i18n';
import { TenantThemeProvider } from '@/lib/theme/TenantThemeProvider';
import { TeacherPanel } from './TeacherPanel';

const MOCK_STUDENT: StudentDetailDto = {
  id: 'student-1',
  academyId: 'acad-1',
  userId: 'user-1',
  guardianUserId: null,
  fullName: 'Bruno Alves',
  cpf: '11122233344',
  birthDate: '1994-03-20',
  sex: 'M',
  avatarUrl: null,
  resolvedAvatarUrl: 'avatar-adult-m',
  addressJson: null,
  email: 'bruno@dojo.test',
  phone: '21999991111',
  enrollmentDate: '2026-02-01',
  planType: 'Mensal',
  paymentMethod: 'Pix',
  otherModalityName: null,
  status: 'Active',
  medicalCertificateStatus: 'PendingUpload',
  medicalCertificateUrl: null,
  medicalCertificateValidUntil: null,
  legacyPaperSigned: false,
  waiverAcceptedAtUtc: '2026-02-01T10:00:00Z',
  waiverIp: '127.0.0.1',
  waiverStudentSignatureUrl: null,
  waiverGuardianSignatureUrl: null,
  lgpdConsentAcceptedAtUtc: '2026-02-01T10:00:00Z',
  lgpdConsentVersion: '1.0',
  latestParq: null,
  modalityIds: ['mod-1'],
  teacherIds: ['teacher-1'],
  modalities: [{ id: 'mod-1', name: 'Jiu-Jitsu' }],
  teachers: [],
  comorbidityFlags: [
    {
      id: 'flag-1',
      studentId: 'student-1',
      createdByUserId: 'teacher-user-1',
      title: 'Asma leve',
      description: 'Manter bombinha próxima ao tatame',
      severity: 'Attention',
      isActive: true,
      createdAtUtc: '2026-02-02T10:00:00Z',
    },
  ],
  isUpToDate: false,
  openInvoicesCount: 1,
  overdueInvoicesCount: 1,
  openInvoices: [
    {
      id: 'inv-1',
      studentId: 'student-1',
      subscriptionId: 'sub-1',
      externalChargeId: 'ext-1',
      amountCents: 20000,
      paidAmountCents: null,
      dueDate: '2026-11-10',
      status: 'Overdue',
      boletoUrl: null,
      boletoBarcode: null,
      pixCopyPaste: null,
      paidAtUtc: null,
      manualPaymentMethod: null,
      canceledReason: null,
    },
  ],
};

function renderTeacherPanel() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <I18nProvider>
        <TenantThemeProvider>
          <TeacherPanel />
        </TenantThemeProvider>
      </I18nProvider>
    </QueryClientProvider>
  );
}

describe('TeacherPanel', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('FiltersAssignedStudents_ByComorbidityAndFinancialStatus', async () => {
    const getSpy = vi.spyOn(apiClient, 'get').mockResolvedValue([MOCK_STUDENT]);

    renderTeacherPanel();

    await waitFor(() => {
      expect(screen.getByText('Bruno Alves')).toBeInTheDocument();
    });
    expect(screen.getByText('Asma leve')).toBeInTheDocument();

    // Toggle "Com Comorbidade" chip
    fireEvent.click(screen.getByRole('button', { name: /Com Comorbidade/i }));

    await waitFor(() => {
      expect(getSpy).toHaveBeenCalledWith('/api/teacher/students?hasComorbidity=true');
    });

    // Change financial select to Overdue (Inadimplente)
    const selectButton = screen.getByRole('combobox', { name: /Financeiro/i });
    fireEvent.mouseDown(selectButton);
    const listbox = await screen.findByRole('listbox');
    fireEvent.click(within(listbox).getByRole('option', { name: 'Inadimplente' }));

    await waitFor(() => {
      expect(getSpy).toHaveBeenCalledWith(
        '/api/teacher/students?hasComorbidity=true&financialStatus=Overdue'
      );
    });
  });

  it('AddsComorbidityHighlightFlag_FromStudentDetailDrawer', async () => {
    const createdFlag: ComorbidityFlagDto = {
      id: 'flag-2',
      studentId: 'student-1',
      createdByUserId: 'teacher-user-1',
      title: 'Hipertensão severa',
      description: 'Evitar esforços isométricos prolongados',
      severity: 'Critical',
      isActive: true,
      createdAtUtc: '2026-11-28T10:00:00Z',
    };

    let currentStudent: StudentDetailDto = MOCK_STUDENT;

    vi.spyOn(apiClient, 'get').mockImplementation(async (path: string) => {
      if (path.startsWith('/api/students/student-1')) {
        return currentStudent;
      }
      return [currentStudent];
    });

    const postSpy = vi.spyOn(apiClient, 'post').mockImplementation(async () => {
      currentStudent = {
        ...currentStudent,
        comorbidityFlags: [...(currentStudent.comorbidityFlags ?? []), createdFlag],
      };
      return createdFlag;
    });

    renderTeacherPanel();

    await waitFor(() => {
      expect(screen.getByText('Bruno Alves')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: /Ver ficha/i }));

    await waitFor(() => {
      expect(screen.getByRole('button', { name: /Adicionar Comorbidade/i })).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: /Adicionar Comorbidade/i }));

    const dialog = await screen.findByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Título do Alerta/i), {
      target: { value: 'Hipertensão severa' },
    });
    fireEvent.change(within(dialog).getByLabelText(/Descrição/i), {
      target: { value: 'Evitar esforços isométricos prolongados' },
    });

    const severityCombo = within(dialog).getByRole('combobox', { name: /Severidade/i });
    fireEvent.mouseDown(severityCombo);
    const severityList = await screen.findByRole('listbox');
    fireEvent.click(within(severityList).getByRole('option', { name: 'Crítico' }));

    fireEvent.click(within(dialog).getByRole('button', { name: /Salvar Alerta/i }));

    await waitFor(() => {
      expect(postSpy).toHaveBeenCalledWith('/api/students/student-1/comorbidities', {
        title: 'Hipertensão severa',
        description: 'Evitar esforços isométricos prolongados',
        severity: 'Critical',
      });
    });

    await waitFor(() => {
      expect(screen.getAllByText('Hipertensão severa').length).toBeGreaterThan(0);
    });
  });
});
