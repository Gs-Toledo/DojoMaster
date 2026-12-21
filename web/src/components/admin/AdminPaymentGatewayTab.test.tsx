import React from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AdminPaymentGatewayTab } from '@/components/admin/AdminPaymentGatewayTab';
import { apiClient } from '@/lib/api/client';

vi.mock('@/lib/api/client', () => ({
  ApiClientError: class ApiClientError extends Error {
    errorCode: string;
    apiMessage: string;
    constructor(errorCode: string, apiMessage: string) {
      super(apiMessage);
      this.errorCode = errorCode;
      this.apiMessage = apiMessage;
    }
  },
  apiClient: {
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
  },
}));

describe('AdminPaymentGatewayTab', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(apiClient.get).mockResolvedValue({
      isConfigured: true,
      usingGlobalFallback: false,
      provider: 'Asaas',
      environment: 'Sandbox',
      apiKeyMasked: '••••9a3f',
      connectedAccountName: 'CT Michael Queixo Ltda',
      connectedAccountDocument: '**.***.***/0001-99',
      connectedWalletId: 'wal_9a3f',
      isActive: true,
      webhookUrl: '/api/webhooks/asaas/ct-michael-queixo',
      webhookTokenMasked: '••••abcd',
      lastTestedAtUtc: '2026-12-21T10:00:00Z',
      updatedAtUtc: '2026-12-21T10:00:00Z',
      auditLogs: [],
    });
    vi.mocked(apiClient.post).mockResolvedValue({
      isValid: true,
      accountName: 'CT Michael Queixo Ltda',
      maskedDocument: '**.***.***/0001-99',
      walletId: 'wal_9a3f',
    });
    vi.mocked(apiClient.put).mockResolvedValue({
      isConfigured: true,
      usingGlobalFallback: false,
      provider: 'Asaas',
      environment: 'Production',
      apiKeyMasked: '••••7777',
      connectedAccountName: 'CT Oficial Ltda',
      connectedAccountDocument: '**.***.***/0001-88',
      connectedWalletId: 'wal_7777',
      isActive: true,
      webhookUrl: '/api/webhooks/asaas/ct-michael-queixo',
      webhookTokenMasked: '••••ef99',
      lastTestedAtUtc: '2026-12-21T11:00:00Z',
      updatedAtUtc: '2026-12-21T11:00:00Z',
      auditLogs: [],
      revealedWebhookToken: 'whsec_new_secret_token_99',
    });
  });

  it('displays masked account destination, tests connection, and requires ConfirmDialog before saving key', async () => {
    const onNotify = vi.fn();
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <AdminPaymentGatewayTab onNotify={onNotify} />
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByText(/CT Michael Queixo Ltda/)).toBeInTheDocument();
      expect(screen.getByText(/••••9a3f/)).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: 'Testar conexão' }));
    await waitFor(() => {
      expect(screen.getByText(/Conexão confirmada!/)).toBeInTheDocument();
    });

    fireEvent.change(screen.getByLabelText(/Nova Chave de API Asaas/i), {
      target: { value: 'test_asaas_key_7777' },
    });
    fireEvent.change(screen.getByLabelText(/Sua senha atual de Administrador/i), {
      target: { value: 'Admin@123' },
    });

    fireEvent.click(screen.getByRole('button', { name: 'Salvar chave segura' }));
    expect(screen.getByText('Confirmar alteração da conta de recebimento?')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Confirmar e salvar' }));

    await waitFor(() => {
      expect(apiClient.put).toHaveBeenCalledWith(
        '/api/academies/me/payment-config',
        expect.objectContaining({
          apiKey: 'test_asaas_key_7777',
          currentPassword: 'Admin@123',
        })
      );
      expect(screen.getByText('whsec_new_secret_token_99')).toBeInTheDocument();
    });
  });
});
