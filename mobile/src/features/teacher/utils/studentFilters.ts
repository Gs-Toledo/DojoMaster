import type { ComorbidityFlagDto, StudentDetailDto } from '@dojomaster/shared/types';

export type ComorbiditySeverityLevel = 'Critical' | 'Attention' | 'Info';

export interface TeacherStudentFilters {
  search: string;
  onlyOverdue: boolean;
  onlyWithComorbidities: boolean;
}

const SEVERITY_PRIORITY: Record<ComorbiditySeverityLevel, number> = {
  Critical: 3,
  Attention: 2,
  Info: 1,
};

function normalizeSeverity(severity: string): ComorbiditySeverityLevel {
  switch (severity.trim().toLowerCase()) {
    case 'critical':
    case 'high':
      return 'Critical';
    case 'attention':
    case 'medium':
      return 'Attention';
    default:
      return 'Info';
  }
}

export function getHighestComorbiditySeverity(
  flags?: readonly ComorbidityFlagDto[] | null
): ComorbiditySeverityLevel | null {
  if (!flags || flags.length === 0) {
    return null;
  }

  let highest: ComorbiditySeverityLevel | null = null;
  for (const flag of flags) {
    if (!flag.isActive) {
      continue;
    }
    const level = normalizeSeverity(flag.severity);
    if (!highest || SEVERITY_PRIORITY[level] > SEVERITY_PRIORITY[highest]) {
      highest = level;
    }
  }

  return highest;
}

export function getStudentOverdueCount(student: StudentDetailDto): number {
  return student.financialSummary?.overdueInvoicesCount ?? student.overdueInvoicesCount ?? 0;
}

export function getStudentOpenInvoicesCount(student: StudentDetailDto): number {
  return student.financialSummary?.openInvoicesCount ?? student.openInvoicesCount ?? 0;
}

function matchesSearch(student: StudentDetailDto, normalizedSearch: string): boolean {
  if (!normalizedSearch) {
    return true;
  }

  if (student.fullName.toLowerCase().includes(normalizedSearch)) {
    return true;
  }
  if (student.email?.toLowerCase().includes(normalizedSearch)) {
    return true;
  }
  if (student.cpf?.toLowerCase().includes(normalizedSearch)) {
    return true;
  }

  return (student.modalities ?? []).some((modality) =>
    modality.name.toLowerCase().includes(normalizedSearch)
  );
}

export function filterTeacherStudents(
  students: readonly StudentDetailDto[],
  filters: Partial<TeacherStudentFilters>
): StudentDetailDto[] {
  const normalizedSearch = (filters.search ?? '').trim().toLowerCase();
  const onlyOverdue = Boolean(filters.onlyOverdue);
  const onlyWithComorbidities = Boolean(filters.onlyWithComorbidities);

  return students.filter((student) => {
    if (!matchesSearch(student, normalizedSearch)) {
      return false;
    }
    if (onlyOverdue && getStudentOverdueCount(student) <= 0) {
      return false;
    }
    if (onlyWithComorbidities && getHighestComorbiditySeverity(student.comorbidityFlags) === null) {
      return false;
    }
    return true;
  });
}
