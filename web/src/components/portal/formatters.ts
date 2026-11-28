import type {
  MedicalCertificateStatus,
  PaymentMethodPreference,
  PlanType,
  StudentStatus,
} from '@/lib/api/types';

export type NormalizedStudentStatus = 'Active' | 'Paused' | 'Inactive' | 'Anonymized';
export type NormalizedMedicalCertStatus =
  | 'NotRequired'
  | 'PendingUpload'
  | 'PendingReview'
  | 'Approved'
  | 'Rejected';

const STUDENT_STATUS_BY_INDEX: NormalizedStudentStatus[] = [
  'Active',
  'Paused',
  'Inactive',
  'Anonymized',
];

const MEDICAL_CERT_BY_INDEX: NormalizedMedicalCertStatus[] = [
  'NotRequired',
  'PendingUpload',
  'PendingReview',
  'Approved',
  'Rejected',
];

const PLAN_TYPE_BY_INDEX = ['Mensal', 'Trimestral', 'Anual'] as const;

const PAYMENT_METHOD_BY_INDEX = [
  'BoletoBolix',
  'Pix',
  'CreditCardRecurring',
  'PosCard',
  'Cash',
] as const;

export function normalizeStudentStatus(status: StudentStatus): NormalizedStudentStatus {
  if (typeof status === 'number') {
    return STUDENT_STATUS_BY_INDEX[status] ?? 'Active';
  }
  return status;
}

export function normalizeMedicalCertStatus(
  status: MedicalCertificateStatus
): NormalizedMedicalCertStatus {
  if (typeof status === 'number') {
    return MEDICAL_CERT_BY_INDEX[status] ?? 'NotRequired';
  }
  return status;
}

export function normalizePlanType(plan: PlanType): string {
  if (typeof plan === 'number') {
    return PLAN_TYPE_BY_INDEX[plan] ?? 'Mensal';
  }
  return plan;
}

export function normalizePaymentMethod(method: PaymentMethodPreference): string {
  if (typeof method === 'number') {
    return PAYMENT_METHOD_BY_INDEX[method] ?? 'Pix';
  }
  return method;
}

export function formatBrlFromCents(cents: number): string {
  return new Intl.NumberFormat('pt-BR', {
    style: 'currency',
    currency: 'BRL',
  }).format(cents / 100);
}

export function formatPtBrDate(value?: string | null): string {
  if (!value) {
    return '—';
  }

  const dateOnlyMatch = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value.trim());
  if (dateOnlyMatch) {
    const [, year, month, day] = dateOnlyMatch;
    return `${day}/${month}/${year}`;
  }

  const parsed = new Date(value);
  if (Number.isNaN(parsed.getTime())) {
    return value;
  }

  return new Intl.DateTimeFormat('pt-BR', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(parsed);
}

export function sanitizeFilenameSegment(name: string): string {
  const cleaned = name
    .normalize('NFD')
    .replaceAll(/[\u0300-\u036f]/g, '')
    .replaceAll(/[^a-zA-Z0-9._-]+/g, '-');
  let start = 0;
  let end = cleaned.length;
  while (start < end && cleaned.codePointAt(start) === 45) {
    start += 1;
  }
  while (end > start && cleaned.codePointAt(end - 1) === 45) {
    end -= 1;
  }
  return cleaned.slice(start, end) || 'aluno';
}

export function triggerBlobDownload(blob: Blob, filename: string): void {
  const objectUrl = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = objectUrl;
  anchor.download = filename;
  document.body.appendChild(anchor);
  anchor.click();
  document.body.removeChild(anchor);
  URL.revokeObjectURL(objectUrl);
}
