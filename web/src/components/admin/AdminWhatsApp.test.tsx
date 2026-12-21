import React from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AdminWhatsApp, renderWhatsAppPreview } from '@/components/admin/AdminWhatsApp';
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
    put: vi.fn(),
  },
}));

describe('AdminWhatsApp guided editor', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(apiClient.get).mockImplementation(async (path: string) => {
      if (path === '/api/billing/notification-rules') {
        return [
          {
            id: 'r1',
            triggerType: 'BeforeDue',
            daysOffset: -3,
            templateName: 'cobranca_lembrete',
            isActive: true,
            messageTemplate: 'Olá {{nome_aluno}}!',
          },
        ];
      }
      return [];
    });
    vi.mocked(apiClient.put).mockResolvedValue([]);
  });

  it('replaces placeholders with realistic sample values in preview', () => {
    const rendered = renderWhatsAppPreview('Oi {{nome_aluno}}, valor {{valor}} em {{vencimento}}');
    expect(rendered).toContain('Lucas Oliveira');
    expect(rendered).toContain('R$ 180,00');
    expect(rendered).toContain('10/12/2026');
  });

  it('inserts variable chips into template, updates live preview, and confirms before saving', async () => {
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <AdminWhatsApp />
      </QueryClientProvider>
    );

    await waitFor(() => {
      expect(screen.getByTestId('whatsapp-live-preview')).toHaveTextContent('Olá Lucas Oliveira!');
    });

    fireEvent.click(screen.getByText('Valor da fatura ({{valor}})'));
    expect(screen.getByTestId('whatsapp-live-preview')).toHaveTextContent('R$ 180,00');

    fireEvent.click(screen.getByRole('button', { name: /Salvar Régua/i }));
    expect(screen.getByText('Salvar regras do Bot WhatsApp?')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Salvar regras/i }));

    await waitFor(() => {
      expect(apiClient.put).toHaveBeenCalledWith(
        '/api/billing/notification-rules',
        expect.objectContaining({
          rules: expect.arrayContaining([
            expect.objectContaining({
              triggerType: 'BeforeDue',
              messageTemplate: 'Olá {{nome_aluno}}! {{valor}}',
            }),
          ]),
        })
      );
    });
  });
});
