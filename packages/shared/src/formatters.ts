const HEX_COLOR_REGEX = /^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$/;
const ISO_DATE_ONLY_REGEX = /^(\d{4})-(\d{2})-(\d{2})$/;

export const ALLOWED_CERTIFICATE_MIME_TYPES = [
  'application/pdf',
  'image/png',
  'image/jpeg',
  'image/webp',
] as const;

export type AllowedCertificateMimeType = (typeof ALLOWED_CERTIFICATE_MIME_TYPES)[number];

export function formatCurrencyBrl(cents: number): string {
  return new Intl.NumberFormat('pt-BR', {
    style: 'currency',
    currency: 'BRL',
  }).format(cents / 100);
}

export function formatDateBr(iso?: string | null): string {
  if (!iso) {
    return '—';
  }

  const trimmed = iso.trim();
  const dateOnlyMatch = ISO_DATE_ONLY_REGEX.exec(trimmed);
  if (dateOnlyMatch) {
    const [, year, month, day] = dateOnlyMatch;
    return `${day}/${month}/${year}`;
  }

  const parsed = new Date(trimmed);
  if (Number.isNaN(parsed.getTime())) {
    return iso;
  }

  return new Intl.DateTimeFormat('pt-BR', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(parsed);
}

export function sanitizeHexColor(hex: string | null | undefined, fallback: string): string {
  if (!hex) {
    return fallback;
  }
  const trimmed = hex.trim();
  return HEX_COLOR_REGEX.test(trimmed) ? trimmed : fallback;
}

export function isAllowedCertificateMimeType(mime: string | null | undefined): boolean {
  if (!mime) {
    return false;
  }
  const normalized = mime.trim().toLowerCase();
  return (ALLOWED_CERTIFICATE_MIME_TYPES as readonly string[]).includes(normalized);
}
