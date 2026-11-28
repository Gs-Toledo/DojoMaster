'use client';

import React, { createContext, useCallback, useContext, useMemo, useState } from 'react';
import ptBR from './pt-BR.json';

export type Locale = 'pt-BR';

type TranslationDictionary = Record<string, unknown>;

const dictionaries: Record<Locale, TranslationDictionary> = {
  'pt-BR': ptBR,
};

function resolveKey(dictionary: TranslationDictionary, key: string): string | undefined {
  const parts = key.split('.');
  let current: unknown = dictionary;

  for (const part of parts) {
    if (current && typeof current === 'object' && part in (current as Record<string, unknown>)) {
      current = (current as Record<string, unknown>)[part];
    } else {
      return undefined;
    }
  }

  return typeof current === 'string' ? current : undefined;
}

export function translate(
  key: string,
  params?: Record<string, string | number>,
  locale: Locale = 'pt-BR'
): string {
  const dictionary = dictionaries[locale] ?? dictionaries['pt-BR'];
  const raw = resolveKey(dictionary, key) ?? key;

  if (!params) {
    return raw;
  }

  return raw.replace(/\{(\w+)\}/g, (_, token: string) => {
    const value = params[token];
    return value !== undefined ? String(value) : `{${token}}`;
  });
}

export function translateApiError(
  errorCode?: string | null,
  fallbackMessage?: string | null,
  locale: Locale = 'pt-BR'
): string {
  if (errorCode) {
    const errorKey = `errors.${errorCode}`;
    const dictionary = dictionaries[locale] ?? dictionaries['pt-BR'];
    const mapped = resolveKey(dictionary, errorKey);
    if (mapped) {
      return mapped;
    }
  }

  if (fallbackMessage && fallbackMessage.trim().length > 0) {
    return fallbackMessage;
  }

  return translate('errors.UNKNOWN_ERROR', undefined, locale);
}

interface I18nContextValue {
  locale: Locale;
  setLocale: (locale: Locale) => void;
  t: (key: string, params?: Record<string, string | number>) => string;
  translateApiError: (errorCode?: string | null, fallbackMessage?: string | null) => string;
}

const I18nContext = createContext<I18nContextValue>({
  locale: 'pt-BR',
  setLocale: () => {},
  t: (key, params) => translate(key, params, 'pt-BR'),
  translateApiError: (errorCode, fallbackMessage) =>
    translateApiError(errorCode, fallbackMessage, 'pt-BR'),
});

export function I18nProvider({
  children,
  initialLocale = 'pt-BR',
}: {
  children: React.ReactNode;
  initialLocale?: Locale;
}) {
  const [locale, setLocale] = useState<Locale>(initialLocale);

  const t = useCallback(
    (key: string, params?: Record<string, string | number>) => translate(key, params, locale),
    [locale]
  );

  const tApiError = useCallback(
    (errorCode?: string | null, fallbackMessage?: string | null) =>
      translateApiError(errorCode, fallbackMessage, locale),
    [locale]
  );

  const value = useMemo<I18nContextValue>(
    () => ({
      locale,
      setLocale,
      t,
      translateApiError: tApiError,
    }),
    [locale, t, tApiError]
  );

  return React.createElement(I18nContext.Provider, { value }, children);
}

export function useI18n(): I18nContextValue {
  return useContext(I18nContext);
}
