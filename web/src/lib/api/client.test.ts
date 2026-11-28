import { describe, expect, it, vi } from 'vitest';
import {
  formatCurrencyBrl,
  formatDateBr,
  isAllowedCertificateMimeType,
  sanitizeHexColor,
} from '@dojomaster/shared/formatters';
import { ApiClient, ApiClientError, type TokenStorage } from './client';

function createMemoryStorage(initial?: { accessToken?: string | null; refreshToken?: string | null }): TokenStorage {
  let accessToken = initial?.accessToken ?? null;
  let refreshToken = initial?.refreshToken ?? null;
  return {
    getAccessToken: () => accessToken,
    getRefreshToken: () => refreshToken,
    setTokens: (tokens) => {
      accessToken = tokens.accessToken;
      refreshToken = tokens.refreshToken;
    },
    clearTokens: () => {
      accessToken = null;
      refreshToken = null;
    },
  };
}

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

describe('ApiClient', () => {
  it('refreshes access token once on 401 and retries original requests with new token', async () => {
    const storage = createMemoryStorage({
      accessToken: 'expired-access-token',
      refreshToken: 'valid-refresh-token',
    });

    let refreshCalls = 0;
    const authHeadersSeen: string[] = [];

    const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const headers = new Headers(init?.headers);

      if (url.endsWith('/api/auth/refresh')) {
        refreshCalls += 1;
        return jsonResponse({
          accessToken: 'fresh-access-token',
          refreshToken: 'fresh-refresh-token',
          expiresAtUtc: '2026-11-28T05:00:00Z',
        });
      }

      const authHeader = headers.get('Authorization') ?? '';
      authHeadersSeen.push(authHeader);

      if (authHeader === 'Bearer expired-access-token') {
        return jsonResponse({ errorCode: 'UNAUTHORIZED', message: 'Expired' }, 401);
      }

      if (authHeader === 'Bearer fresh-access-token') {
        return jsonResponse({ ok: true, path: url });
      }

      return jsonResponse({ errorCode: 'UNAUTHORIZED', message: 'Missing' }, 401);
    });

    const client = new ApiClient({
      baseUrl: 'http://localhost:5000',
      tokenStorage: storage,
      fetchImpl: fetchMock as unknown as typeof fetch,
    });

    const [resA, resB] = await Promise.all([
      client.get<{ ok: boolean; path: string }>('/api/students'),
      client.get<{ ok: boolean; path: string }>('/api/auth/me'),
    ]);

    expect(refreshCalls).toBe(1);
    expect(resA.ok).toBe(true);
    expect(resB.ok).toBe(true);
    expect(storage.getAccessToken()).toBe('fresh-access-token');
    expect(storage.getRefreshToken()).toBe('fresh-refresh-token');
    expect(authHeadersSeen.filter((h) => h === 'Bearer fresh-access-token')).toHaveLength(2);
  });

  it('clears tokens and throws ApiClientError when refresh fails', async () => {
    const storage = createMemoryStorage({
      accessToken: 'expired-token',
      refreshToken: 'revoked-refresh-token',
    });
    const onUnauthorized = vi.fn();

    const fetchMock = vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input);
      if (url.endsWith('/api/auth/refresh')) {
        return jsonResponse({ errorCode: 'INVALID_REFRESH_TOKEN', message: 'Revoked' }, 401);
      }
      return jsonResponse({ errorCode: 'UNAUTHORIZED', message: 'Expired' }, 401);
    });

    const client = new ApiClient({
      baseUrl: 'http://localhost:5000',
      tokenStorage: storage,
      fetchImpl: fetchMock as unknown as typeof fetch,
      onUnauthorized,
    });

    await expect(client.get('/api/auth/me')).rejects.toBeInstanceOf(ApiClientError);
    expect(storage.getAccessToken()).toBeNull();
    expect(storage.getRefreshToken()).toBeNull();
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
  });

  it('supports async TokenStorage and exposes getEnrollmentPdfUrl', async () => {
    let accessToken: string | null = 'async-expired-token';
    let refreshToken: string | null = 'async-refresh-token';

    const asyncStorage: TokenStorage = {
      getAccessToken: async () => accessToken,
      getRefreshToken: async () => refreshToken,
      setTokens: async (tokens) => {
        accessToken = tokens.accessToken;
        refreshToken = tokens.refreshToken;
      },
      clearTokens: async () => {
        accessToken = null;
        refreshToken = null;
      },
    };

    let refreshCalls = 0;
    const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      const headers = new Headers(init?.headers);

      if (url.endsWith('/api/auth/refresh')) {
        refreshCalls += 1;
        return jsonResponse({
          accessToken: 'async-fresh-token',
          refreshToken: 'async-fresh-refresh',
          expiresAtUtc: '2026-11-28T06:00:00Z',
        });
      }

      if (headers.get('Authorization') === 'Bearer async-expired-token') {
        return jsonResponse({ errorCode: 'UNAUTHORIZED', message: 'Expired' }, 401);
      }

      return jsonResponse({ ok: true });
    });

    const client = new ApiClient({
      baseUrl: 'https://api.dojomaster.app/',
      tokenStorage: asyncStorage,
      fetchImpl: fetchMock as unknown as typeof fetch,
    });

    const [a, b] = await Promise.all([
      client.get<{ ok: boolean }>('/api/me/profiles'),
      client.get<{ ok: boolean }>('/api/auth/me'),
    ]);

    expect(a.ok).toBe(true);
    expect(b.ok).toBe(true);
    expect(refreshCalls).toBe(1);
    expect(await asyncStorage.getAccessToken()).toBe('async-fresh-token');
    expect(client.getEnrollmentPdfUrl('stu-123')).toBe(
      'https://api.dojomaster.app/api/students/stu-123/enrollment-pdf'
    );
  });
});

describe('@dojomaster/shared formatters', () => {
  it('formats currency, dates, hex colors, and validates certificate MIME types', () => {
    expect(formatCurrencyBrl(15050)).toContain('150,50');
    expect(formatDateBr('2026-05-10')).toBe('10/05/2026');
    expect(formatDateBr(null)).toBe('—');
    expect(sanitizeHexColor('#B91C1C', '#000000')).toBe('#B91C1C');
    expect(sanitizeHexColor('invalid', '#1E293B')).toBe('#1E293B');
    expect(isAllowedCertificateMimeType('application/pdf')).toBe(true);
    expect(isAllowedCertificateMimeType('image/webp')).toBe(true);
    expect(isAllowedCertificateMimeType('application/zip')).toBe(false);
  });
});
