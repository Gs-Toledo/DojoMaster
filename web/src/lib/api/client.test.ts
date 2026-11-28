import { describe, expect, it, vi } from 'vitest';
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
});
