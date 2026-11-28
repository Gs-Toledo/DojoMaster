import {
  ApiClient,
  ApiClientError,
  createMemoryTokenStorage,
  type ApiClientConfig,
  type RequestOptions,
  type TokenStorage,
} from '@dojomaster/shared/client';

export {
  ApiClient,
  ApiClientError,
  createMemoryTokenStorage,
  type ApiClientConfig,
  type RequestOptions,
  type TokenStorage,
};

function stripTrailingSlashes(url: string): string {
  let end = url.length;
  while (end > 0 && url.codePointAt(end - 1) === 47) {
    end -= 1;
  }
  return url.slice(0, end);
}

export const DEFAULT_API_BASE_URL =
  (process.env.NEXT_PUBLIC_API_URL && stripTrailingSlashes(process.env.NEXT_PUBLIC_API_URL)) ||
  'http://localhost:5000';

const ACCESS_TOKEN_KEY = 'dojomaster_access_token';
const REFRESH_TOKEN_KEY = 'dojomaster_refresh_token';

export function createBrowserTokenStorage(): TokenStorage {
  let memoryAccess: string | null = null;
  let memoryRefresh: string | null = null;

  const hasLocalStorage = () =>
    typeof window !== 'undefined' && typeof window.localStorage !== 'undefined';

  return {
    getAccessToken() {
      if (hasLocalStorage()) {
        return window.localStorage.getItem(ACCESS_TOKEN_KEY);
      }
      return memoryAccess;
    },
    getRefreshToken() {
      if (hasLocalStorage()) {
        return window.localStorage.getItem(REFRESH_TOKEN_KEY);
      }
      return memoryRefresh;
    },
    setTokens(tokens) {
      memoryAccess = tokens.accessToken;
      memoryRefresh = tokens.refreshToken;
      if (hasLocalStorage()) {
        window.localStorage.setItem(ACCESS_TOKEN_KEY, tokens.accessToken);
        window.localStorage.setItem(REFRESH_TOKEN_KEY, tokens.refreshToken);
      }
    },
    clearTokens() {
      memoryAccess = null;
      memoryRefresh = null;
      if (hasLocalStorage()) {
        window.localStorage.removeItem(ACCESS_TOKEN_KEY);
        window.localStorage.removeItem(REFRESH_TOKEN_KEY);
      }
    },
  };
}

export const apiClient = new ApiClient({
  baseUrl: DEFAULT_API_BASE_URL,
  tokenStorage: createBrowserTokenStorage(),
});
