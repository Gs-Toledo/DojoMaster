import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { ApiClient, TokenStorage } from '@dojomaster/shared/client';
import type { AuthTokenResponse, CurrentUserDto } from '@dojomaster/shared/types';
import { apiClient as defaultApiClient } from '@/adapters/apiClient';
import { getAcademySlug, setAcademySlug as persistAcademySlug } from '@/adapters/secureTokenStorage';
import { useTenantTheme } from './TenantThemeProvider';

export function getRoleHomePath(role?: string | null): string {
  switch (role) {
    case 'Member':
      return '/(portal)';
    case 'Teacher':
    case 'Admin':
      return '/(teacher)';
    default:
      return '/login';
  }
}

export interface AuthContextValue {
  user: CurrentUserDto | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  academySlug: string | null;
  apiClient: ApiClient;
  tokenStorage: TokenStorage;
  login: (academySlug: string, identifier: string, password: string) => Promise<CurrentUserDto>;
  logout: () => Promise<void>;
  refreshCurrentUser: () => Promise<CurrentUserDto | null>;
  getRoleHomePath: (role?: string | null) => string;
}

const AuthContext = createContext<AuthContextValue>({
  user: null,
  isLoading: true,
  isAuthenticated: false,
  academySlug: null,
  apiClient: defaultApiClient,
  tokenStorage: defaultApiClient.getTokenStorage(),
  login: async () => {
    throw new Error('AuthProvider not mounted');
  },
  logout: async () => {},
  refreshCurrentUser: async () => null,
  getRoleHomePath,
});

export interface AuthProviderProps {
  children: React.ReactNode;
  client?: ApiClient;
}

export function AuthProvider({
  children,
  client = defaultApiClient,
}: Readonly<AuthProviderProps>) {
  const [user, setUser] = useState<CurrentUserDto | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [academySlug, setAcademySlugState] = useState<string | null>(null);
  const { loadBrandingBySlug } = useTenantTheme();
  const queryClient = useQueryClient();

  const logout = useCallback(async () => {
    await client.getTokenStorage().clearTokens();
    queryClient.clear();
    setUser(null);
  }, [client, queryClient]);

  const refreshCurrentUser = useCallback(async (): Promise<CurrentUserDto | null> => {
    const tokenStorage = client.getTokenStorage();
    const [accessToken, refreshToken] = await Promise.all([
      tokenStorage.getAccessToken(),
      tokenStorage.getRefreshToken(),
    ]);

    if (!accessToken && !refreshToken) {
      setUser(null);
      return null;
    }

    try {
      const me = await client.get<CurrentUserDto>('/api/auth/me');
      setUser(me);
      return me;
    } catch {
      await tokenStorage.clearTokens();
      queryClient.clear();
      setUser(null);
      return null;
    }
  }, [client, queryClient]);

  useEffect(() => {
    client.setOnUnauthorized(() => {
      queryClient.clear();
      setUser(null);
    });

    let cancelled = false;
    (async () => {
      const storedSlug = await getAcademySlug();
      if (!cancelled && storedSlug) {
        setAcademySlugState(storedSlug);
        await loadBrandingBySlug(storedSlug);
      }

      await refreshCurrentUser();
      if (!cancelled) {
        setIsLoading(false);
      }
    })();

    return () => {
      cancelled = true;
      client.setOnUnauthorized(undefined);
    };
  }, [client, loadBrandingBySlug, queryClient, refreshCurrentUser]);

  const login = useCallback(
    async (slug: string, identifier: string, password: string): Promise<CurrentUserDto> => {
      const normalizedSlug = slug.trim().toLowerCase();
      const tokens = await client.post<AuthTokenResponse>(
        '/api/auth/login',
        {
          academySlug: normalizedSlug,
          identifier: identifier.trim(),
          password,
        },
        { authenticated: false }
      );

      queryClient.clear();
      await client.getTokenStorage().setTokens(tokens);
      await persistAcademySlug(normalizedSlug);
      setAcademySlugState(normalizedSlug);

      const [me] = await Promise.all([
        client.get<CurrentUserDto>('/api/auth/me'),
        loadBrandingBySlug(normalizedSlug),
      ]);

      setUser(me);
      return me;
    },
    [client, loadBrandingBySlug, queryClient]
  );

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isLoading,
      isAuthenticated: Boolean(user),
      academySlug,
      apiClient: client,
      tokenStorage: client.getTokenStorage(),
      login,
      logout,
      refreshCurrentUser,
      getRoleHomePath,
    }),
    [user, isLoading, academySlug, client, login, logout, refreshCurrentUser]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  return useContext(AuthContext);
}
