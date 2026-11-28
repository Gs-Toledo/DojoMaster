'use client';

import React, { createContext, useCallback, useContext, useMemo, useState } from 'react';
import { translate, translateApiError, type Locale } from '@dojomaster/shared/i18n';

export { translate, translateApiError, type Locale };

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
