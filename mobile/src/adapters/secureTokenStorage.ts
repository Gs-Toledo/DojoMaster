import * as SecureStore from 'expo-secure-store';
import type { TokenStorage } from '@dojomaster/shared/client';

const ACCESS_TOKEN_KEY = 'dojomaster_access_token';
const REFRESH_TOKEN_KEY = 'dojomaster_refresh_token';
const ACADEMY_SLUG_KEY = 'dojomaster_academy_slug';

export function createSecureTokenStorage(): TokenStorage {
  return {
    async getAccessToken(): Promise<string | null> {
      return SecureStore.getItemAsync(ACCESS_TOKEN_KEY);
    },
    async getRefreshToken(): Promise<string | null> {
      return SecureStore.getItemAsync(REFRESH_TOKEN_KEY);
    },
    async setTokens(tokens): Promise<void> {
      await Promise.all([
        SecureStore.setItemAsync(ACCESS_TOKEN_KEY, tokens.accessToken),
        SecureStore.setItemAsync(REFRESH_TOKEN_KEY, tokens.refreshToken),
      ]);
    },
    async clearTokens(): Promise<void> {
      await Promise.all([
        SecureStore.deleteItemAsync(ACCESS_TOKEN_KEY),
        SecureStore.deleteItemAsync(REFRESH_TOKEN_KEY),
      ]);
    },
  };
}

export async function getAcademySlug(): Promise<string | null> {
  return SecureStore.getItemAsync(ACADEMY_SLUG_KEY);
}

export async function setAcademySlug(slug: string | null): Promise<void> {
  const normalized = slug?.trim().toLowerCase();
  if (normalized) {
    await SecureStore.setItemAsync(ACADEMY_SLUG_KEY, normalized);
  } else {
    await SecureStore.deleteItemAsync(ACADEMY_SLUG_KEY);
  }
}
