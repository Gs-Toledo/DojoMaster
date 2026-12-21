'use client';

import { useQuery } from '@tanstack/react-query';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { AcademyBrandingDto } from '@/lib/api/types';
import { queryKeys } from '@/lib/query/queryKeys';

export const PUBLIC_ACADEMIES_CACHE_KEY = 'dojomaster_public_academies_cache_v1';
export const PUBLIC_ACADEMIES_TTL_MS = 30 * 60 * 1000; // 30 minutos

interface CachedAcademiesPayload {
  data: AcademyBrandingDto[];
  cachedAt: number;
}

export function isServerUnavailableError(error: unknown): boolean {
  if (error instanceof ApiClientError) {
    return (
      error.status === 0 ||
      error.errorCode === 'NETWORK_ERROR' ||
      error.status === 502 ||
      error.status === 503 ||
      error.status === 504
    );
  }

  return error instanceof TypeError;
}

function readCachedAcademies(): CachedAcademiesPayload | null {
  if (typeof window === 'undefined' || typeof window.localStorage === 'undefined') {
    return null;
  }

  try {
    const raw = window.localStorage.getItem(PUBLIC_ACADEMIES_CACHE_KEY);
    if (!raw) {
      return null;
    }

    const parsed = JSON.parse(raw) as Partial<CachedAcademiesPayload>;
    if (!Array.isArray(parsed.data) || typeof parsed.cachedAt !== 'number') {
      return null;
    }

    if (Date.now() - parsed.cachedAt > PUBLIC_ACADEMIES_TTL_MS) {
      return null;
    }

    return { data: parsed.data, cachedAt: parsed.cachedAt };
  } catch {
    return null;
  }
}

function writeCachedAcademies(data: AcademyBrandingDto[]): void {
  if (typeof window === 'undefined' || typeof window.localStorage === 'undefined') {
    return;
  }

  try {
    const payload: CachedAcademiesPayload = {
      data,
      cachedAt: Date.now(),
    };
    window.localStorage.setItem(PUBLIC_ACADEMIES_CACHE_KEY, JSON.stringify(payload));
  } catch {
    // Ignore storage quota or private-mode failures.
  }
}

export function usePublicAcademies() {
  const cached = readCachedAcademies();

  return useQuery({
    queryKey: queryKeys.publicAcademies,
    queryFn: async () => {
      const data = await apiClient.get<AcademyBrandingDto[]>('/api/public/academies', {
        authenticated: false,
      });
      if (data.length > 0) {
        writeCachedAcademies(data);
      }
      return data;
    },
    initialData: cached?.data,
    initialDataUpdatedAt: cached?.cachedAt,
    staleTime: PUBLIC_ACADEMIES_TTL_MS,
    gcTime: PUBLIC_ACADEMIES_TTL_MS * 2,
    refetchOnWindowFocus: false,
    retry: 1,
  });
}
