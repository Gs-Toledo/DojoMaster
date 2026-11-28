import React from 'react';
import { Text } from 'react-native';
import { fireEvent, render, waitFor } from '@testing-library/react-native';
import { QueryClient } from '@tanstack/react-query';
import { ApiClient } from '@dojomaster/shared/client';
import type { AcademyBrandingDto, CurrentUserDto } from '@dojomaster/shared/types';
import { createSecureTokenStorage, setAcademySlug } from '@/adapters/secureTokenStorage';
import { AuthProvider, useAuth } from '@/providers/AuthContext';
import { QueryProvider } from '@/providers/QueryProvider';
import {
  DEFAULT_PRIMARY_COLOR,
  DEFAULT_SECONDARY_COLOR,
  TenantThemeProvider,
  useTenantTheme,
} from '@/providers/TenantThemeProvider';
import { LoginForm } from './LoginForm';

function createJsonResponse(body: unknown, status = 200): Response {
  return {
    ok: status >= 200 && status < 300,
    status,
    statusText: status === 200 ? 'OK' : 'Error',
    headers: new Headers({ 'content-type': 'application/json' }),
    json: async () => body,
    text: async () => JSON.stringify(body),
  } as unknown as Response;
}

function ThemeProbe() {
  const { theme } = useTenantTheme();
  return (
    <>
      <Text testID="theme-primary">{theme.colors.primary}</Text>
      <Text testID="theme-secondary">{theme.colors.secondary}</Text>
    </>
  );
}

function renderLoginFlow(
  fetchImpl: typeof fetch,
  onSuccess?: (user: CurrentUserDto) => void
) {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false, gcTime: 0 },
      mutations: { retry: false, gcTime: 0 },
    },
  });

  const client = new ApiClient({
    baseUrl: 'http://localhost:5000',
    tokenStorage: createSecureTokenStorage(),
    fetchImpl,
  });

  return render(
    <QueryProvider client={queryClient}>
      <TenantThemeProvider client={client}>
        <AuthProvider client={client}>
          <ThemeProbe />
          <LoginForm onSuccess={onSuccess} />
        </AuthProvider>
      </TenantThemeProvider>
    </QueryProvider>
  );
}

describe('LoginForm', () => {
  it('loads tenant branding and submits login credentials', async () => {
    const brandingDto: AcademyBrandingDto = {
      id: 'acad-1',
      name: 'Academia Bushido',
      slug: 'academia-bushido',
      addressDisplay: 'Rua das Artes, 100 - Niterói/RJ',
      logoUrl: null,
      iconUrl: null,
      watermarkUrl: null,
      bannerUrl: null,
      primaryColor: '#0F766E',
      secondaryColor: '#D97706',
    };

    const userDto: CurrentUserDto = {
      id: 'user-1',
      academyId: 'acad-1',
      email: 'aluno@bushido.com',
      cpf: null,
      role: 'Member',
    };

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.includes('/api/public/academies/academia-bushido/branding')) {
          return createJsonResponse(brandingDto);
        }
        if (url.endsWith('/api/auth/login')) {
          return createJsonResponse({
            accessToken: 'jwt-access',
            refreshToken: 'jwt-refresh',
            expiresAtUtc: '2027-01-01T00:00:00Z',
          });
        }
        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(userDto);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    const onSuccess = jest.fn();
    const { getByTestId } = renderLoginFlow(fetchMock, onSuccess);

    fireEvent.changeText(getByTestId('input-academy-slug'), 'academia-bushido');
    fireEvent.press(getByTestId('button-load-branding'));

    await waitFor(() => {
      expect(getByTestId('academy-title').props.children).toBe('Academia Bushido');
      expect(getByTestId('theme-primary').props.children).toBe('#0F766E');
      expect(getByTestId('theme-secondary').props.children).toBe('#D97706');
    });

    fireEvent.changeText(getByTestId('input-identifier'), 'aluno@bushido.com');
    fireEvent.changeText(getByTestId('input-password'), 'SenhaForte123!');
    fireEvent.press(getByTestId('button-login-submit'));

    await waitFor(() => {
      expect(onSuccess).toHaveBeenCalledWith(userDto);
    });
  });

  it('shows translated pt-BR error when login fails or slug not found', async () => {
    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.includes('/branding')) {
          return createJsonResponse(
            { errorCode: 'ACADEMY_NOT_FOUND', message: 'Not found' },
            404
          );
        }
        if (url.endsWith('/api/auth/login')) {
          return createJsonResponse(
            { errorCode: 'INVALID_CREDENTIALS', message: 'Invalid credentials' },
            401
          );
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Error' }, 500);
      }
    );

    const { getByTestId } = renderLoginFlow(fetchMock);

    fireEvent.changeText(getByTestId('input-academy-slug'), 'academia-inexistente');
    fireEvent.press(getByTestId('button-load-branding'));

    await waitFor(() => {
      expect(getByTestId('login-error').props.children).toBe(
        'Academia não encontrada para este código.'
      );
    });

    fireEvent.changeText(getByTestId('input-identifier'), 'aluno@bushido.com');
    fireEvent.changeText(getByTestId('input-password'), 'errada');
    fireEvent.press(getByTestId('button-login-submit'));

    await waitFor(() => {
      expect(getByTestId('login-error').props.children).toBe('E-mail/CPF ou senha inválidos.');
    });
  });

  it('falls back to default theme colors on invalid branding hex color', async () => {
    const invalidBrandingDto: AcademyBrandingDto = {
      id: 'acad-2',
      name: 'Dojo Inválido',
      slug: 'dojo-invalido',
      addressDisplay: null,
      logoUrl: null,
      iconUrl: null,
      watermarkUrl: null,
      bannerUrl: null,
      primaryColor: 'not-a-hex',
      secondaryColor: '#ZZZZZZ',
    };

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.includes('/api/public/academies/dojo-invalido/branding')) {
          return createJsonResponse(invalidBrandingDto);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Error' }, 404);
      }
    );

    const { getByTestId } = renderLoginFlow(fetchMock);

    fireEvent.changeText(getByTestId('input-academy-slug'), 'dojo-invalido');
    fireEvent.press(getByTestId('button-load-branding'));

    await waitFor(() => {
      expect(getByTestId('academy-title').props.children).toBe('Dojo Inválido');
      expect(getByTestId('theme-primary').props.children).toBe(DEFAULT_PRIMARY_COLOR);
      expect(getByTestId('theme-secondary').props.children).toBe(DEFAULT_SECONDARY_COLOR);
    });
  });

  it('allows clearing academySlug after savedSlug hydration and clears query cache on logout', async () => {
    await setAcademySlug('ct-anterior');

    const queryClient = new QueryClient({
      defaultOptions: {
        queries: { retry: false, gcTime: 0 },
        mutations: { retry: false, gcTime: 0 },
      },
    });
    queryClient.setQueryData(['meProfiles'], [{ id: 'stale-student' }]);

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async () => createJsonResponse({ errorCode: 'ACADEMY_NOT_FOUND', message: 'Not found' }, 404)
    );

    const client = new ApiClient({
      baseUrl: 'http://localhost:5000',
      tokenStorage: createSecureTokenStorage(),
      fetchImpl: fetchMock,
    });

    let logoutFn: (() => Promise<void>) | undefined;
    function AuthProbe() {
      const { logout } = useAuth();
      logoutFn = logout;
      return null;
    }

    const { getByTestId } = render(
      <QueryProvider client={queryClient}>
        <TenantThemeProvider client={client}>
          <AuthProvider client={client}>
            <AuthProbe />
            <LoginForm />
          </AuthProvider>
        </TenantThemeProvider>
      </QueryProvider>
    );

    await waitFor(() => {
      expect(getByTestId('input-academy-slug').props.value).toBe('ct-anterior');
    });

    fireEvent.changeText(getByTestId('input-academy-slug'), '');
    expect(getByTestId('input-academy-slug').props.value).toBe('');

    await logoutFn?.();
    expect(queryClient.getQueryData(['meProfiles'])).toBeUndefined();
  });
});
