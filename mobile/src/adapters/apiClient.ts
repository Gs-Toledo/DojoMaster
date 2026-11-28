import { ApiClient, DEFAULT_SHARED_API_BASE_URL } from '@dojomaster/shared/client';
import { createSecureTokenStorage } from './secureTokenStorage';

const apiBaseUrl = process.env.EXPO_PUBLIC_API_BASE_URL ?? DEFAULT_SHARED_API_BASE_URL;

export const apiClient = new ApiClient({
  baseUrl: apiBaseUrl,
  tokenStorage: createSecureTokenStorage(),
});
