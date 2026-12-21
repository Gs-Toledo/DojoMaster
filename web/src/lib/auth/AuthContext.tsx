'use client';

import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { usePathname, useRouter } from 'next/navigation';
import { useQueryClient } from '@tanstack/react-query';
import { sanitizeEmailOrIdentifier, sanitizePassword } from '@dojomaster/shared/sanitizers';
import { apiClient } from '@/lib/api/client';
import type { AuthTokenResponse, CurrentUserDto, UpdateProfileRequest } from '@/lib/api/types';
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
  updateProfile: (payload: UpdateProfileRequest) => Promise<CurrentUserDto>;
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
  updateProfile: async () => {
    throw new Error('AuthProvider not mounted');
  },
  logout: () => {},
  refreshCurrentUser: async () => null,
  getRoleHomePath,
});

export function AuthProvider({ children }: Readonly<{ children: React.ReactNode }>) {
  const [user, setUser] = useState<CurrentUserDto | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [academySlug, setAcademySlug] = useState<string | null>(null);
  const { loadBrandingBySlug } = useTenantTheme();
  const queryClient = useQueryClient();
  const router = useRouter();
  const pathname = usePathname();

  useEffect(() => {
    if (
      !isLoading &&
      user?.mustChangePassword &&
      pathname &&
      pathname !== '/primeiro-acesso' &&
      pathname !== '/login'
    ) {
      router.replace('/primeiro-acesso');
    }
  }, [isLoading, pathname, router, user]);

  const logout = useCallback(() => {
    Promise.resolve(apiClient.getTokenStorage().clearTokens()).catch(() => {});
    queryClient.clear();
    setUser(null);
  }, [queryClient]);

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
      queryClient.clear();
      setUser(null);
      return null;
    }
  }, [queryClient]);

  useEffect(() => {
    apiClient.setOnUnauthorized(() => {
      queryClient.clear();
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
  }, [queryClient, refreshCurrentUser]);

  const login = useCallback(
    async (slug: string, identifier: string, password: string): Promise<CurrentUserDto> => {
      const normalizedSlug = slug.trim().toLowerCase();
      const sanitizedIdentifier = sanitizeEmailOrIdentifier(identifier);
      const sanitizedPassword = sanitizePassword(password);

      const tokens = await apiClient.post<AuthTokenResponse>(
        '/api/auth/login',
        {
          academySlug: normalizedSlug,
          identifier: sanitizedIdentifier,
          password: sanitizedPassword,
        },
        { authenticated: false }
      );

      queryClient.clear();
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
    [loadBrandingBySlug, queryClient]
  );

  const updateProfile = useCallback(async (payload: UpdateProfileRequest): Promise<CurrentUserDto> => {
    const updated = await apiClient.put<CurrentUserDto>('/api/auth/me', payload);
    setUser(updated);
    return updated;
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isLoading,
      isAuthenticated: Boolean(user),
      academySlug,
      login,
      updateProfile,
      logout,
      refreshCurrentUser,
      getRoleHomePath,
    }),
    [user, isLoading, academySlug, login, updateProfile, logout, refreshCurrentUser]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  return useContext(AuthContext);
}
