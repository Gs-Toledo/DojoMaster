import { ApiClient, ApiClientError } from '@dojomaster/shared/client';
import { createSecureTokenStorage } from './secureTokenStorage';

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

describe('ApiClient with secureTokenStorage', () => {
  it('attaches bearer token and parses json', async () => {
    const tokenStorage = createSecureTokenStorage();
    await tokenStorage.setTokens({
      accessToken: 'access-token-1',
      refreshToken: 'refresh-token-1',
    });

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (_input, init) => {
        const headers = new Headers(init?.headers);
        expect(headers.get('Authorization')).toBe('Bearer access-token-1');
        return createJsonResponse({ id: 'user-1', role: 'Member' });
      }
    );

    const client = new ApiClient({
      baseUrl: 'http://localhost:5000',
      tokenStorage,
      fetchImpl: fetchMock,
    });

    const result = await client.get<{ id: string; role: string }>('/api/auth/me');

    expect(result).toEqual({ id: 'user-1', role: 'Member' });
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it('concurrent 401 triggers single refresh and retries both requests', async () => {
    const tokenStorage = createSecureTokenStorage();
    await tokenStorage.setTokens({
      accessToken: 'expired-access',
      refreshToken: 'valid-refresh',
    });

    let refreshCount = 0;

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input, init) => {
        const url = String(input);

        if (url.endsWith('/api/auth/refresh')) {
          refreshCount += 1;
          await new Promise((resolve) => setTimeout(resolve, 15));
          return createJsonResponse({
            accessToken: 'fresh-access',
            refreshToken: 'fresh-refresh',
            expiresAtUtc: '2027-01-01T00:00:00Z',
          });
        }

        const headers = new Headers(init?.headers);
        const authHeader = headers.get('Authorization');

        if (authHeader === 'Bearer expired-access') {
          return createJsonResponse(
            { errorCode: 'INVALID_REFRESH_TOKEN', message: 'Expired' },
            401
          );
        }

        expect(authHeader).toBe('Bearer fresh-access');
        return createJsonResponse({ url });
      }
    );

    const client = new ApiClient({
      baseUrl: 'http://localhost:5000',
      tokenStorage,
      fetchImpl: fetchMock,
    });

    const [resA, resB] = await Promise.all([
      client.get<{ url: string }>('/api/me/profiles'),
      client.get<{ url: string }>('/api/auth/me'),
    ]);

    expect(refreshCount).toBe(1);
    expect(resA.url).toContain('/api/me/profiles');
    expect(resB.url).toContain('/api/auth/me');
    expect(await tokenStorage.getAccessToken()).toBe('fresh-access');
    expect(await tokenStorage.getRefreshToken()).toBe('fresh-refresh');
  });

  it('failed refresh clears tokens and invokes onUnauthorized', async () => {
    const tokenStorage = createSecureTokenStorage();
    await tokenStorage.setTokens({
      accessToken: 'expired-access',
      refreshToken: 'revoked-refresh',
    });

    const onUnauthorized = jest.fn();

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.endsWith('/api/auth/refresh')) {
          return createJsonResponse(
            { errorCode: 'INVALID_REFRESH_TOKEN', message: 'Revoked' },
            401
          );
        }
        return createJsonResponse({ errorCode: 'UNAUTHORIZED', message: 'Unauthorized' }, 401);
      }
    );

    const client = new ApiClient({
      baseUrl: 'http://localhost:5000',
      tokenStorage,
      fetchImpl: fetchMock,
      onUnauthorized,
    });

    await expect(client.get('/api/auth/me')).rejects.toBeInstanceOf(ApiClientError);

    expect(onUnauthorized).toHaveBeenCalledTimes(1);
    expect(await tokenStorage.getAccessToken()).toBeNull();
    expect(await tokenStorage.getRefreshToken()).toBeNull();
  });
});
