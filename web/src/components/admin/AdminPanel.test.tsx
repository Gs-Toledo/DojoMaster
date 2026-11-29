import React from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { apiClient } from '@/lib/api/client';
import type {
  AcademyBrandingDto,
  FinancialDashboardDto,
  InvoiceDto,
  StudentsDashboardDto,
} from '@/lib/api/types';
import { I18nProvider } from '@/lib/i18n';
import { TenantThemeProvider } from '@/lib/theme/TenantThemeProvider';
import { AdminBilling } from './AdminBilling';
import { AdminBranding } from './AdminBranding';
import { AdminDashboard } from './AdminDashboard';

const MOCK_FINANCIAL: FinancialDashboardDto = {
  year: 2026,
  month: 11,
  expectedRevenueCents: 1250000,
  receivedRevenueCents: 980000,
  overdueAmountCents: 270000,
  overdueStudentsCount: 3,
  upcomingDueInvoices: [
    {
      invoiceId: 'inv-up-1',
      studentId: 'stu-1',
      studentName: 'Ana Paula',
      amountCents: 20000,
      dueDate: '2026-11-30',
      status: 'Pending',
    },
  ],
  overdueInvoices: [
    {
      invoiceId: 'inv-ov-1',
      studentId: 'stu-2',
      studentName: 'Diego Costa',
      amountCents: 18000,
      dueDate: '2026-11-10',
      status: 'Overdue',
    },
  ],
};

const MOCK_STUDENTS_DASHBOARD: StudentsDashboardDto = {
  activeStudentsCount: 42,
  pausedStudentsCount: 4,
  inactiveStudentsCount: 6,
  pendingMedicalCertificateCount: 2,
  studentsWithComorbiditiesCount: 5,
  byModality: [
    { modalityName: 'Jiu-Jitsu', studentCount: 30 },
    { modalityName: 'Muay Thai', studentCount: 12 },
  ],
};

const MOCK_INVOICES: InvoiceDto[] = [
  {
    id: 'inv-100',
    studentId: 'stu-1',
    subscriptionId: 'sub-1',
    externalChargeId: 'ext-100',
    amountCents: 20000,
    paidAmountCents: null,
    dueDate: '2026-11-15',
    status: 'Overdue',
    boletoUrl: null,
    boletoBarcode: null,
    pixCopyPaste: null,
    paidAtUtc: null,
    manualPaymentMethod: null,
    canceledReason: null,
  },
];

function renderWithProviders(ui: React.ReactElement) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <I18nProvider>
        <TenantThemeProvider>{ui}</TenantThemeProvider>
      </I18nProvider>
    </QueryClientProvider>
  );
}

describe('AdminPanel', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('RendersFinancialAndStudentDashboards_WithFormattedBrlKpisAndTables', async () => {
    vi.spyOn(apiClient, 'get').mockImplementation(async (path: string) => {
      if (path.startsWith('/api/dashboard/financial')) {
        return MOCK_FINANCIAL;
      }
      if (path.startsWith('/api/dashboard/students')) {
        return MOCK_STUDENTS_DASHBOARD;
      }
      return [];
    });

    renderWithProviders(<AdminDashboard />);

    await waitFor(() => {
      expect(screen.getByText(/R\$\s*12\.500,00/)).toBeInTheDocument();
    });

    expect(screen.getByText(/R\$\s*9\.800,00/)).toBeInTheDocument();
    expect(screen.getByText(/R\$\s*2\.700,00/)).toBeInTheDocument();
    expect(screen.getByText(/3 aluno\(s\) inadimplente\(s\)/)).toBeInTheDocument();
    expect(screen.getByText('Ana Paula')).toBeInTheDocument();
    expect(screen.getByText('Diego Costa')).toBeInTheDocument();
    expect(screen.getByText('Jiu-Jitsu')).toBeInTheDocument();
    expect(screen.getByText('Muay Thai')).toBeInTheDocument();
  });

  it('TriggersManualPaymentAndWhatsAppResend_OnInvoicesTab', async () => {
    vi.spyOn(apiClient, 'get').mockImplementation(async (path: string) => {
      if (path.startsWith('/api/invoices')) {
        return MOCK_INVOICES;
      }
      return [];
    });

    const postSpy = vi.spyOn(apiClient, 'post').mockResolvedValue({});

    renderWithProviders(<AdminBilling initialTab={2} />);

    await waitFor(() => {
      expect(screen.getByRole('button', { name: /Baixa Manual/i })).toBeInTheDocument();
    });

    // Click Reenviar WhatsApp -> confirm dialog
    fireEvent.click(screen.getByRole('button', { name: /Reenviar WhatsApp/i }));
    const resendDialog = await screen.findByRole('dialog');
    fireEvent.click(within(resendDialog).getByRole('button', { name: /Confirmar/i }));
    await waitFor(() => {
      expect(postSpy).toHaveBeenCalledWith('/api/invoices/inv-100/resend-whatsapp');
    });
    await waitFor(() => {
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });

    // Click Baixa Manual -> confirm dialog
    fireEvent.click(screen.getByRole('button', { name: /Baixa Manual/i }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: /Confirmar/i }));

    await waitFor(() => {
      expect(postSpy).toHaveBeenCalledWith('/api/invoices/inv-100/pay-manual', {
        paymentMethod: 'Cash',
        paidAmountCents: 20000,
      });
    });
  });

  it('UpdatesAcademyBranding_AndAppliesLiveTheme', async () => {
    const updatedBranding: AcademyBrandingDto = {
      id: 'acad-1',
      name: 'Academia Bushido',
      slug: 'academia-bushido',
      addressDisplay: 'Rua Central, 100',
      logoUrl: null,
      iconUrl: null,
      watermarkUrl: null,
      bannerUrl: null,
      primaryColor: '#0F766E',
      secondaryColor: '#0F172A',
    };

    const putSpy = vi.spyOn(apiClient, 'put').mockResolvedValue(updatedBranding);

    renderWithProviders(<AdminBranding />);

    fireEvent.change(screen.getByLabelText(/Nome da Academia/i), {
      target: { value: 'Academia Bushido' },
    });
    fireEvent.change(screen.getByLabelText(/Cor Primária/i), {
      target: { value: '#0F766E' },
    });
    fireEvent.change(screen.getByLabelText(/Cor Secundária/i), {
      target: { value: '#0F172A' },
    });

    fireEvent.click(screen.getByRole('button', { name: /Salvar Identidade Visual/i }));
    const confirmDialog = await screen.findByRole('dialog');
    fireEvent.click(within(confirmDialog).getByRole('button', { name: /Confirmar/i }));

    await waitFor(() => {
      expect(putSpy).toHaveBeenCalledWith(
        '/api/academies/me/branding',
        expect.objectContaining({
          name: 'Academia Bushido',
          primaryColor: '#0F766E',
          secondaryColor: '#0F172A',
        })
      );
    });
  });
});
