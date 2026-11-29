const CONTROL_OR_INVISIBLE_REGEX = /[\u0000-\u001F\u007F\u200B-\u200D\uFEFF]/g;

export function stripInvisibleChars(value: string): string {
  return value.replaceAll(CONTROL_OR_INVISIBLE_REGEX, '');
}

export function sanitizeEmailOrIdentifier(value: string): string {
  const trimmed = stripInvisibleChars(value).trim();
  if (trimmed.includes('@')) {
    return trimmed.replaceAll(/\s+/g, '');
  }
  return trimmed;
}

export function sanitizePassword(value: string): string {
  return stripInvisibleChars(value).trim();
}
