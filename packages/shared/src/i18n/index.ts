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

  return raw.replaceAll(/\{(\w+)\}/g, (_, token: string) => {
    const value = params[token];
    return value === undefined ? `{${token}}` : String(value);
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
