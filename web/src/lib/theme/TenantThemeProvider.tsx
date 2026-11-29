'use client';

import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import CssBaseline from '@mui/material/CssBaseline';
import { createTheme, ThemeProvider } from '@mui/material/styles';
import { apiClient } from '@/lib/api/client';
import type { AcademyBrandingDto } from '@/lib/api/types';

export const DEFAULT_PRIMARY_COLOR = '#B91C1C';
export const DEFAULT_SECONDARY_COLOR = '#1E293B';

export type ColorMode = 'light' | 'dark';

const BRANDING_STORAGE_KEY = 'dojomaster_academy_branding';
const COLOR_MODE_STORAGE_KEY = 'dojomaster_color_mode';
const HEX_COLOR_REGEX = /^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$/;

function normalizeHexColor(color: string | null | undefined, fallback: string): string {
  if (!color) {
    return fallback;
  }
  const trimmed = color.trim();
  return HEX_COLOR_REGEX.test(trimmed) ? trimmed : fallback;
}

export function buildTenantTheme(branding: AcademyBrandingDto | null, mode: ColorMode = 'light') {
  const primaryMain = normalizeHexColor(branding?.primaryColor, DEFAULT_PRIMARY_COLOR);
  const secondaryMain = normalizeHexColor(branding?.secondaryColor, DEFAULT_SECONDARY_COLOR);

  return createTheme({
    palette: {
      mode,
      primary: {
        main: primaryMain,
      },
      secondary: {
        main: secondaryMain,
      },
      background:
        mode === 'dark'
          ? {
              default: '#0F172A',
              paper: '#1E293B',
            }
          : {
              default: '#F8FAFC',
              paper: '#FFFFFF',
            },
    },
    shape: {
      borderRadius: 10,
    },
    typography: {
      fontFamily: '"Inter", "Roboto", "Helvetica", "Arial", sans-serif',
      h4: {
        fontWeight: 700,
      },
      h5: {
        fontWeight: 700,
      },
      h6: {
        fontWeight: 600,
      },
    },
    components: {
      MuiButton: {
        styleOverrides: {
          root: {
            textTransform: 'none',
            fontWeight: 600,
          },
        },
      },
      MuiCard: {
        defaultProps: {
          elevation: 1,
        },
      },
    },
  });
}

interface TenantThemeContextValue {
  branding: AcademyBrandingDto | null;
  colorMode: ColorMode;
  isLoadingBranding: boolean;
  setBranding: (dto: AcademyBrandingDto | null) => void;
  setColorMode: (mode: ColorMode) => void;
  toggleColorMode: () => void;
  loadBrandingBySlug: (slug: string) => Promise<AcademyBrandingDto | null>;
}

const TenantThemeContext = createContext<TenantThemeContextValue>({
  branding: null,
  colorMode: 'light',
  isLoadingBranding: false,
  setBranding: () => {},
  setColorMode: () => {},
  toggleColorMode: () => {},
  loadBrandingBySlug: async () => null,
});

export function TenantThemeProvider({ children }: Readonly<{ children: React.ReactNode }>) {
  const [branding, setBrandingState] = useState<AcademyBrandingDto | null>(null);
  const [colorMode, setColorModeState] = useState<ColorMode>('light');
  const [isLoadingBranding, setIsLoadingBranding] = useState(false);

  useEffect(() => {
    if (typeof window === 'undefined') {
      return;
    }
    try {
      const cached = window.localStorage.getItem(BRANDING_STORAGE_KEY);
      if (cached) {
        const parsed = JSON.parse(cached) as AcademyBrandingDto;
        if (parsed && typeof parsed.slug === 'string') {
          setBrandingState(parsed);
        }
      }
      const savedMode = window.localStorage.getItem(COLOR_MODE_STORAGE_KEY);
      if (savedMode === 'light' || savedMode === 'dark') {
        setColorModeState(savedMode);
      }
    } catch {
      // Ignore malformed cached preferences
    }
  }, []);

  const setBranding = useCallback((dto: AcademyBrandingDto | null) => {
    setBrandingState(dto);
    if (typeof window !== 'undefined') {
      try {
        if (dto && typeof window.localStorage?.setItem === 'function') {
          window.localStorage.setItem(BRANDING_STORAGE_KEY, JSON.stringify(dto));
        } else if (!dto && typeof window.localStorage?.removeItem === 'function') {
          window.localStorage.removeItem(BRANDING_STORAGE_KEY);
        }
      } catch {
        // Ignore storage errors
      }
    }
  }, []);

  const setColorMode = useCallback((mode: ColorMode) => {
    setColorModeState(mode);
    if (typeof window !== 'undefined') {
      try {
        if (typeof window.localStorage?.setItem === 'function') {
          window.localStorage.setItem(COLOR_MODE_STORAGE_KEY, mode);
        }
      } catch {
        // Ignore storage errors
      }
    }
  }, []);

  const toggleColorMode = useCallback(() => {
    setColorModeState((prev) => {
      const next: ColorMode = prev === 'light' ? 'dark' : 'light';
      if (typeof window !== 'undefined') {
        try {
          if (typeof window.localStorage?.setItem === 'function') {
            window.localStorage.setItem(COLOR_MODE_STORAGE_KEY, next);
          }
        } catch {
          // Ignore storage errors
        }
      }
      return next;
    });
  }, []);

  const loadBrandingBySlug = useCallback(
    async (slug: string): Promise<AcademyBrandingDto | null> => {
      const normalizedSlug = slug.trim().toLowerCase();
      if (!normalizedSlug) {
        return null;
      }

      setIsLoadingBranding(true);
      try {
        const dto = await apiClient.get<AcademyBrandingDto>(
          `/api/public/academies/${encodeURIComponent(normalizedSlug)}/branding`,
          { authenticated: false }
        );
        setBranding(dto);
        return dto;
      } catch {
        return null;
      } finally {
        setIsLoadingBranding(false);
      }
    },
    [setBranding]
  );

  const theme = useMemo(() => buildTenantTheme(branding, colorMode), [branding, colorMode]);

  const contextValue = useMemo<TenantThemeContextValue>(
    () => ({
      branding,
      colorMode,
      isLoadingBranding,
      setBranding,
      setColorMode,
      toggleColorMode,
      loadBrandingBySlug,
    }),
    [branding, colorMode, isLoadingBranding, setBranding, setColorMode, toggleColorMode, loadBrandingBySlug]
  );

  return (
    <TenantThemeContext.Provider value={contextValue}>
      <ThemeProvider theme={theme}>
        <CssBaseline />
        {children}
      </ThemeProvider>
    </TenantThemeContext.Provider>
  );
}

export function useTenantTheme(): TenantThemeContextValue {
  return useContext(TenantThemeContext);
}
