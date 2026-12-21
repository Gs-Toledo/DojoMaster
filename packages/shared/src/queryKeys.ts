export const queryKeys = {
  publicAcademies: ['publicAcademies'] as const,
  branding: (slug: string) => ['branding', slug] as const,
  publicModalities: (slug: string) => ['publicModalities', slug] as const,
  meProfiles: ['meProfiles'] as const,
  teacherStudents: (filters?: Record<string, string | boolean | undefined>) =>
    ['teacherStudents', filters ?? {}] as const,
  studentDetail: (id: string) => ['studentDetail', id] as const,
  adminStudents: ['adminStudents'] as const,
  adminTeachers: ['adminTeachers'] as const,
  adminModalities: ['adminModalities'] as const,
  adminPlans: ['adminPlans'] as const,
  adminSubscriptions: ['adminSubscriptions'] as const,
  adminInvoices: (status?: string) => ['adminInvoices', status ?? 'all'] as const,
  adminPaymentConfig: ['adminPaymentConfig'] as const,
  notificationRules: ['notificationRules'] as const,
  notificationLogs: (status?: string) => ['notificationLogs', status ?? 'all'] as const,
  financialDashboard: (year: number, month: number) =>
    ['financialDashboard', year, month] as const,
  studentsDashboard: ['studentsDashboard'] as const,
};
