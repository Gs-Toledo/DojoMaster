'use client';

import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { apiClient } from '@/lib/api/client';
import type { AuthTokenResponse, CurrentUserDto } from '@/lib/api/types';
import { useTenantTheme } from '@/lib/theme/TenantThemeProvider';

const ACADEMY_SLUG_STORAGE_KEY = 'dojomaster_academy_slug';

export function getRoleHomePath(role?: string | null): string {
  switch (role) {
    case 'Admin':
      return '/admin';
    case 'Teacher':
      return '/teacher';
    case 'Member':
      return '/portal';
    default:
      return '/login';
  }
}

interface AuthContextValue {
  user: CurrentUserDto | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  academySlug: string | null;
  login: (academySlug: string, identifier: string, password: string) => Promise<CurrentUserDto>;
  logout: () => void;
  refreshCurrentUser: () => Promise<CurrentUserDto | null>;
  getRoleHomePath: (role?: string | null) => string;
}

const AuthContext = createContext<AuthContextValue>({
  user: null,
  isLoading: true,
  isAuthenticated: false,
  academySlug: null,
  login: async () => {
    throw new Error('AuthProvider not mounted');
  },
  logout: () => {},
  refreshCurrentUser: async () => null,
  getRoleHomePath,
});

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<CurrentUserDto | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [academySlug, setAcademySlug] = useState<string | null>(null);
  const { loadBrandingBySlug } = useTenantTheme();

  const logout = useCallback(() => {
    Promise.resolve(apiClient.getTokenStorage().clearTokens()).catch(() => {});
    setUser(null);
  }, []);

  const refreshCurrentUser = useCallback(async (): Promise<CurrentUserDto | null> => {
    const tokenStorage = apiClient.getTokenStorage();
    const [accessToken, refreshToken] = await Promise.all([
      tokenStorage.getAccessToken(),
      tokenStorage.getRefreshToken(),
    ]);
    if (!accessToken && !refreshToken) {
      setUser(null);
      return null;
    }

    try {
      const me = await apiClient.get<CurrentUserDto>('/api/auth/me');
      setUser(me);
      return me;
    } catch {
      await tokenStorage.clearTokens();
      setUser(null);
      return null;
    }
  }, []);

  useEffect(() => {
    apiClient.setOnUnauthorized(() => {
      setUser(null);
    });

    if (typeof window !== 'undefined') {
      const storedSlug = window.localStorage.getItem(ACADEMY_SLUG_STORAGE_KEY);
      if (storedSlug) {
        setAcademySlug(storedSlug);
      }
    }

    let cancelled = false;
    (async () => {
      await refreshCurrentUser();
      if (!cancelled) {
        setIsLoading(false);
      }
    })();

    return () => {
      cancelled = true;
      apiClient.setOnUnauthorized(undefined);
    };
  }, [refreshCurrentUser]);

  const login = useCallback(
    async (slug: string, identifier: string, password: string): Promise<CurrentUserDto> => {
      const normalizedSlug = slug.trim().toLowerCase();
      const tokens = await apiClient.post<AuthTokenResponse>(
        '/api/auth/login',
        {
          academySlug: normalizedSlug,
          identifier: identifier.trim(),
          password,
        },
        { authenticated: false }
      );

      await apiClient.getTokenStorage().setTokens(tokens);

      if (typeof window !== 'undefined') {
        window.localStorage.setItem(ACADEMY_SLUG_STORAGE_KEY, normalizedSlug);
      }
      setAcademySlug(normalizedSlug);

      const [me] = await Promise.all([
        apiClient.get<CurrentUserDto>('/api/auth/me'),
        loadBrandingBySlug(normalizedSlug),
      ]);

      setUser(me);
      return me;
    },
    [loadBrandingBySlug]
  );

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isLoading,
      isAuthenticated: Boolean(user),
      academySlug,
      login,
      logout,
      refreshCurrentUser,
      getRoleHomePath,
    }),
    [user, isLoading, academySlug, login, logout, refreshCurrentUser]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  return useContext(AuthContext);
}
