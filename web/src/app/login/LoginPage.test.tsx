import React from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import LoginPage from '@/app/login/page';
import { PUBLIC_ACADEMIES_CACHE_KEY } from '@/features/auth/hooks/usePublicAcademies';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { AcademyBrandingDto } from '@/lib/api/types';

const mockReplace = vi.fn();
const mockLogin = vi.fn();
const mockSetBranding = vi.fn();

vi.mock('next/navigation', () => ({
  useRouter: () => ({ replace: mockReplace }),
}));

vi.mock('@/lib/auth/AuthContext', () => ({
  useAuth: () => ({
    login: mockLogin,
    academySlug: null,
    getRoleHomePath: () => '/admin',
  }),
}));

vi.mock('@/lib/theme/TenantThemeProvider', () => ({
  useTenantTheme: () => ({
    branding: null,
    setBranding: mockSetBranding,
  }),
}));

vi.mock('@/lib/api/client', () => ({
  ApiClientError: class ApiClientError extends Error {
    status: number;
    errorCode: string;
    apiMessage: string;
    constructor(status: number, errorCode: string, apiMessage: string) {
      super(apiMessage);
      this.status = status;
      this.errorCode = errorCode;
      this.apiMessage = apiMessage;
    }
  },
  apiClient: {
    get: vi.fn(),
  },
}));

const SAMPLE_ACADEMY: AcademyBrandingDto = {
  id: 'acad-1',
  name: 'CT Michael Queixo JJ',
  slug: 'ct-michael-queixo',
  addressDisplay: 'Niterói/RJ',
  logoUrl: null,
  iconUrl: null,
  watermarkUrl: null,
  bannerUrl: null,
  primaryColor: '#B91C1C',
  secondaryColor: '#1E293B',
};

function createTestStorage() {
  const store = new Map<string, string>();
  return {
    getItem: (key: string) => store.get(key) ?? null,
    setItem: (key: string, value: string) => {
      store.set(key, value);
    },
    removeItem: (key: string) => {
      store.delete(key);
    },
    clear: () => {
      store.clear();
    },
    key: (index: number) => Array.from(store.keys())[index] ?? null,
    get length() {
      return store.size;
    },
  } satisfies Storage;
}

function renderLogin() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <LoginPage />
    </QueryClientProvider>
  );
}

describe('LoginPage maintenance banner and academy caching', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    Object.defineProperty(window, 'localStorage', {
      value: createTestStorage(),
      configurable: true,
    });
  });

  it('shows server maintenance message when backend is unreachable and recovers on retry', async () => {
    vi.mocked(apiClient.get)
      .mockRejectedValueOnce(new ApiClientError(0, 'NETWORK_ERROR', 'Network error'))
      .mockRejectedValueOnce(new ApiClientError(0, 'NETWORK_ERROR', 'Network error'))
      .mockResolvedValueOnce([SAMPLE_ACADEMY]);

    renderLogin();

    await waitFor(
      () => {
        expect(screen.getByText('Servidor em manutenção ou fora do ar')).toBeInTheDocument();
      },
      { timeout: 3000 }
    );

    fireEvent.click(screen.getByRole('button', { name: 'Tentar novamente' }));

    await waitFor(() => {
      expect(screen.getByText('CT Michael Queixo JJ')).toBeInTheDocument();
    });

    const cachedRaw = window.localStorage.getItem(PUBLIC_ACADEMIES_CACHE_KEY);
    expect(cachedRaw).toContain('ct-michael-queixo');
  });

  it('uses fresh cached academies without refetching and shows maintenance banner if login hits offline server', async () => {
    window.localStorage.setItem(
      PUBLIC_ACADEMIES_CACHE_KEY,
      JSON.stringify({ data: [SAMPLE_ACADEMY], cachedAt: Date.now() })
    );
    mockLogin.mockRejectedValueOnce(new ApiClientError(503, 'UNKNOWN_ERROR', 'Service Unavailable'));

    renderLogin();

    await waitFor(() => {
      expect(screen.getByText('CT Michael Queixo JJ')).toBeInTheDocument();
    });
    expect(apiClient.get).not.toHaveBeenCalled();

    fireEvent.change(screen.getByLabelText(/E-mail ou CPF/i), {
      target: { value: 'admin@dojomaster.local' },
    });
    fireEvent.change(screen.getByLabelText(/^Senha/i, { selector: 'input' }), {
      target: { value: 'Admin@123' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Entrar' }));

    await waitFor(() => {
      expect(screen.getByText('Servidor em manutenção ou fora do ar')).toBeInTheDocument();
    });
  });
});
