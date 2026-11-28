import type { ApiError, AuthTokenResponse } from './types';

export const DEFAULT_SHARED_API_BASE_URL = 'http://localhost:5000';

export interface TokenStorage {
  getAccessToken(): string | null | Promise<string | null>;
  getRefreshToken(): string | null | Promise<string | null>;
  setTokens(tokens: Pick<AuthTokenResponse, 'accessToken' | 'refreshToken'>): void | Promise<void>;
  clearTokens(): void | Promise<void>;
}

export function createMemoryTokenStorage(initial?: {
  accessToken?: string | null;
  refreshToken?: string | null;
}): TokenStorage {
  let memoryAccess: string | null = initial?.accessToken ?? null;
  let memoryRefresh: string | null = initial?.refreshToken ?? null;

  return {
    getAccessToken() {
      return memoryAccess;
    },
    getRefreshToken() {
      return memoryRefresh;
    },
    setTokens(tokens) {
      memoryAccess = tokens.accessToken;
      memoryRefresh = tokens.refreshToken;
    },
    clearTokens() {
      memoryAccess = null;
      memoryRefresh = null;
    },
  };
}

export class ApiClientError extends Error {
  public readonly status: number;
  public readonly errorCode: string;
  public readonly apiMessage: string;

  constructor(status: number, errorCode: string, apiMessage: string) {
    super(apiMessage || errorCode);
    this.name = 'ApiClientError';
    this.status = status;
    this.errorCode = errorCode;
    this.apiMessage = apiMessage;
  }
}

export interface RequestOptions extends Omit<RequestInit, 'body'> {
  body?: unknown;
  authenticated?: boolean;
}

export interface ApiClientConfig {
  baseUrl?: string;
  tokenStorage?: TokenStorage;
  fetchImpl?: typeof fetch;
  onUnauthorized?: () => void;
}

function stripTrailingSlashes(url: string): string {
  let end = url.length;
  while (end > 0 && url.codePointAt(end - 1) === 47) {
    end -= 1;
  }
  return url.slice(0, end);
}

export class ApiClient {
  private readonly baseUrl: string;
  private readonly tokenStorage: TokenStorage;
  private readonly fetchImpl: typeof fetch;
  private onUnauthorizedCallback?: () => void;
  private refreshPromise: Promise<AuthTokenResponse | null> | null = null;

  constructor(config: ApiClientConfig = {}) {
    this.baseUrl = stripTrailingSlashes(config.baseUrl ?? DEFAULT_SHARED_API_BASE_URL);
    this.tokenStorage = config.tokenStorage ?? createMemoryTokenStorage();
    this.fetchImpl = config.fetchImpl ?? ((input, init) => fetch(input, init));
    this.onUnauthorizedCallback = config.onUnauthorized;
  }

  public setOnUnauthorized(callback?: () => void): void {
    this.onUnauthorizedCallback = callback;
  }

  public getTokenStorage(): TokenStorage {
    return this.tokenStorage;
  }

  public getBaseUrl(): string {
    return this.baseUrl;
  }

  public getEnrollmentPdfUrl(studentId: string): string {
    return this.buildUrl(`/api/students/${encodeURIComponent(studentId)}/enrollment-pdf`);
  }

  private buildUrl(path: string): string {
    if (/^https?:\/\//i.test(path)) {
      return path;
    }
    const normalizedPath = path.startsWith('/') ? path : `/${path}`;
    return `${this.baseUrl}${normalizedPath}`;
  }

  private async parseError(response: Response): Promise<ApiClientError> {
    let errorCode = response.status === 401 ? 'INVALID_REFRESH_TOKEN' : 'UNKNOWN_ERROR';
    let message = response.statusText || 'Request failed';

    try {
      const contentType = response.headers.get('content-type') ?? '';
      if (contentType.includes('application/json')) {
        const data = (await response.json()) as Partial<ApiError>;
        if (data.errorCode) {
          errorCode = data.errorCode;
        }
        if (data.message) {
          message = data.message;
        }
      } else {
        const text = await response.text();
        if (text) {
          message = text;
        }
      }
    } catch {
      // Keep fallback error code/message
    }

    return new ApiClientError(response.status, errorCode, message);
  }

  private async refreshAccessTokenSingleFlight(): Promise<AuthTokenResponse | null> {
    if (this.refreshPromise) {
      return this.refreshPromise;
    }

    this.refreshPromise = (async () => {
      try {
        const refreshToken = await this.tokenStorage.getRefreshToken();
        if (!refreshToken) {
          return null;
        }

        const response = await this.fetchImpl(this.buildUrl('/api/auth/refresh'), {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            Accept: 'application/json',
          },
          body: JSON.stringify({ refreshToken }),
        });

        if (!response.ok) {
          await this.tokenStorage.clearTokens();
          this.onUnauthorizedCallback?.();
          return null;
        }

        const tokens = (await response.json()) as AuthTokenResponse;
        await this.tokenStorage.setTokens(tokens);
        return tokens;
      } catch {
        return null;
      } finally {
        this.refreshPromise = null;
      }
    })();

    return this.refreshPromise;
  }

  private shouldAttemptRefresh(
    response: Response,
    authenticated: boolean,
    hasRetried: boolean,
    path: string
  ): boolean {
    return (
      response.status === 401 &&
      authenticated &&
      !hasRetried &&
      !path.includes('/api/auth/refresh') &&
      !path.includes('/api/auth/login')
    );
  }

  private serializeBody(body: unknown): BodyInit | undefined {
    if (body === undefined) {
      return undefined;
    }
    if (body instanceof FormData) {
      return body;
    }
    return JSON.stringify(body);
  }

  public async request<T>(
    path: string,
    options: RequestOptions = {},
    hasRetried = false
  ): Promise<T> {
    const { body, authenticated = true, headers: extraHeaders, ...rest } = options;

    const headers = new Headers(extraHeaders);
    if (!headers.has('Accept')) {
      headers.set('Accept', 'application/json');
    }
    if (body !== undefined && !(body instanceof FormData) && !headers.has('Content-Type')) {
      headers.set('Content-Type', 'application/json');
    }

    if (authenticated) {
      const token = await this.tokenStorage.getAccessToken();
      if (token) {
        headers.set('Authorization', `Bearer ${token}`);
      }
    }

    let response: Response;
    try {
      response = await this.fetchImpl(this.buildUrl(path), {
        ...rest,
        headers,
        body: this.serializeBody(body),
      });
    } catch {
      throw new ApiClientError(0, 'NETWORK_ERROR', 'Network error');
    }

    if (this.shouldAttemptRefresh(response, authenticated, hasRetried, path)) {
      const refreshed = await this.refreshAccessTokenSingleFlight();
      if (refreshed?.accessToken) {
        return this.request<T>(path, options, true);
      }
    }

    if (!response.ok) {
      throw await this.parseError(response);
    }

    if (response.status === 204) {
      return undefined as T;
    }

    const contentType = response.headers.get('content-type') ?? '';
    if (contentType.includes('application/json')) {
      return (await response.json()) as T;
    }

    return (await response.text()) as unknown as T;
  }

  public get<T>(path: string, options?: Omit<RequestOptions, 'method' | 'body'>): Promise<T> {
    return this.request<T>(path, { ...options, method: 'GET' });
  }

  public post<T>(
    path: string,
    body?: unknown,
    options?: Omit<RequestOptions, 'method' | 'body'>
  ): Promise<T> {
    return this.request<T>(path, { ...options, method: 'POST', body });
  }

  public put<T>(
    path: string,
    body?: unknown,
    options?: Omit<RequestOptions, 'method' | 'body'>
  ): Promise<T> {
    return this.request<T>(path, { ...options, method: 'PUT', body });
  }

  public patch<T>(
    path: string,
    body?: unknown,
    options?: Omit<RequestOptions, 'method' | 'body'>
  ): Promise<T> {
    return this.request<T>(path, { ...options, method: 'PATCH', body });
  }

  public delete<T = void>(
    path: string,
    options?: Omit<RequestOptions, 'method' | 'body'>
  ): Promise<T> {
    return this.request<T>(path, { ...options, method: 'DELETE' });
  }

  public async getBlob(
    path: string,
    options: Omit<RequestOptions, 'method' | 'body'> = {},
    hasRetried = false
  ): Promise<Blob> {
    const { authenticated = true, headers: extraHeaders, ...rest } = options;

    const headers = new Headers(extraHeaders);
    if (authenticated) {
      const token = await this.tokenStorage.getAccessToken();
      if (token) {
        headers.set('Authorization', `Bearer ${token}`);
      }
    }

    let response: Response;
    try {
      response = await this.fetchImpl(this.buildUrl(path), {
        ...rest,
        method: 'GET',
        headers,
      });
    } catch {
      throw new ApiClientError(0, 'NETWORK_ERROR', 'Network error');
    }

    if (this.shouldAttemptRefresh(response, authenticated, hasRetried, path)) {
      const refreshed = await this.refreshAccessTokenSingleFlight();
      if (refreshed?.accessToken) {
        return this.getBlob(path, options, true);
      }
    }

    if (!response.ok) {
      throw await this.parseError(response);
    }

    return response.blob();
  }
}
