import React, { createContext, useCallback, useContext, useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { MD3LightTheme, PaperProvider, type MD3Theme } from 'react-native-paper';
import type { ApiClient } from '@dojomaster/shared/client';
import { sanitizeHexColor } from '@dojomaster/shared/formatters';
import { queryKeys } from '@dojomaster/shared/queryKeys';
import type { AcademyBrandingDto } from '@dojomaster/shared/types';
import { apiClient as defaultApiClient } from '@/adapters/apiClient';

export const DEFAULT_PRIMARY_COLOR = '#1B365D';
export const DEFAULT_SECONDARY_COLOR = '#C8102E';

export function buildTenantPaperTheme(branding: AcademyBrandingDto | null): MD3Theme {
  const primary = sanitizeHexColor(branding?.primaryColor, DEFAULT_PRIMARY_COLOR);
  const secondary = sanitizeHexColor(branding?.secondaryColor, DEFAULT_SECONDARY_COLOR);

  return {
    ...MD3LightTheme,
    colors: {
      ...MD3LightTheme.colors,
      primary,
      secondary,
    },
  };
}

export interface TenantThemeContextValue {
  branding: AcademyBrandingDto | null;
  theme: MD3Theme;
  isLoadingBranding: boolean;
  setBranding: (dto: AcademyBrandingDto | null) => void;
  loadBrandingBySlug: (slug: string) => Promise<AcademyBrandingDto | null>;
}

const defaultTheme = buildTenantPaperTheme(null);

const TenantThemeContext = createContext<TenantThemeContextValue>({
  branding: null,
  theme: defaultTheme,
  isLoadingBranding: false,
  setBranding: () => {},
  loadBrandingBySlug: async () => null,
});

export interface TenantThemeProviderProps {
  children: React.ReactNode;
  client?: ApiClient;
  initialBranding?: AcademyBrandingDto | null;
}

export function TenantThemeProvider({
  children,
  client = defaultApiClient,
  initialBranding = null,
}: Readonly<TenantThemeProviderProps>) {
  const queryClient = useQueryClient();
  const [branding, setBrandingState] = useState<AcademyBrandingDto | null>(initialBranding);
  const [isLoadingBranding, setIsLoadingBranding] = useState(false);

  const setBranding = useCallback((dto: AcademyBrandingDto | null) => {
    setBrandingState(dto);
  }, []);

  const loadBrandingBySlug = useCallback(
    async (slug: string): Promise<AcademyBrandingDto | null> => {
      const normalizedSlug = slug.trim().toLowerCase();
      if (!normalizedSlug) {
        return null;
      }

      setIsLoadingBranding(true);
      try {
        const dto = await queryClient.fetchQuery({
          queryKey: queryKeys.branding(normalizedSlug),
          queryFn: () =>
            client.get<AcademyBrandingDto>(
              `/api/public/academies/${encodeURIComponent(normalizedSlug)}/branding`,
              { authenticated: false }
            ),
        });
        setBrandingState(dto);
        return dto;
      } catch {
        setBrandingState(null);
        return null;
      } finally {
        setIsLoadingBranding(false);
      }
    },
    [client, queryClient]
  );

  const theme = useMemo(() => buildTenantPaperTheme(branding), [branding]);

  const value = useMemo<TenantThemeContextValue>(
    () => ({
      branding,
      theme,
      isLoadingBranding,
      setBranding,
      loadBrandingBySlug,
    }),
    [branding, theme, isLoadingBranding, setBranding, loadBrandingBySlug]
  );

  return (
    <TenantThemeContext.Provider value={value}>
      <PaperProvider theme={theme}>{children}</PaperProvider>
    </TenantThemeContext.Provider>
  );
}

export function useTenantTheme(): TenantThemeContextValue {
  return useContext(TenantThemeContext);
}
