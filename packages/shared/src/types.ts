export interface ApiError {
  errorCode: string;
  message: string;
}

export type UserRole = 'SuperAdmin' | 'Admin' | 'Teacher' | 'Member';

export type PlanType = 0 | 1 | 2 | 'Mensal' | 'Trimestral' | 'Anual';
export type PaymentMethodPreference =
  | 0
  | 1
  | 2
  | 3
  | 4
  | 'BoletoBolix'
  | 'Pix'
  | 'CreditCardRecurring'
  | 'PosCard'
  | 'Cash';
export type Sex = 0 | 1 | 'M' | 'F';
export type StudentStatus = 0 | 1 | 2 | 3 | 'Active' | 'Paused' | 'Inactive' | 'Anonymized';
export type MedicalCertificateStatus =
  | 0
  | 1
  | 2
  | 3
  | 4
  | 'NotRequired'
  | 'PendingUpload'
  | 'PendingReview'
  | 'Approved'
  | 'Rejected';

export interface AcademyBrandingDto {
  id: string;
  name: string;
  slug: string;
  addressDisplay: string | null;
  logoUrl: string | null;
  iconUrl: string | null;
  watermarkUrl: string | null;
  bannerUrl: string | null;
  primaryColor: string;
  secondaryColor: string;
}

export interface UpdateBrandingRequest {
  name?: string | null;
  addressDisplay?: string | null;
  logoUrl?: string | null;
  iconUrl?: string | null;
  watermarkUrl?: string | null;
  bannerUrl?: string | null;
  primaryColor?: string | null;
  secondaryColor?: string | null;
}

export interface LoginRequest {
  academySlug: string;
  identifier: string;
  password: string;
}

export interface RefreshRequest {
  refreshToken: string;
}

export interface AuthTokenResponse {
  accessToken: string;
  refreshToken: string;
  expiresAtUtc: string;
}

export interface CurrentUserDto {
  id: string;
  academyId: string | null;
  email: string;
  cpf: string | null;
  role: UserRole | string;
  fullName?: string | null;
  phoneWhatsapp?: string | null;
  avatarUrl?: string | null;
  mustChangePassword?: boolean;
}

export interface ChangeInitialPasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface StudentImportRowResultDto {
  rowNumber: number;
  fullName: string;
  email: string | null;
  cpf: string | null;
  status: 'Valid' | 'Duplicate' | 'Error' | 'Imported' | string;
  errors: string[];
  temporaryPassword?: string | null;
}

export interface StudentImportResultDto {
  dryRun: boolean;
  totalRows: number;
  validCount: number;
  skippedDuplicateCount: number;
  errorCount: number;
  importedCount: number;
  rows: StudentImportRowResultDto[];
}

export interface UpdateProfileRequest {
  fullName?: string | null;
  phoneWhatsapp?: string | null;
  avatarUrl?: string | null;
  currentPassword?: string | null;
  newPassword?: string | null;
}

export interface ForgotPasswordRequest {
  academySlug: string;
  identifier: string;
}

export interface ResetPasswordRequest {
  token: string;
  newPassword: string;
}

export interface MessageResponse {
  message: string;
}

export interface ModalityDto {
  id: string;
  name: string;
  isActive: boolean;
}

export interface CreateModalityRequest {
  name: string;
}

export interface TeacherDto {
  id: string;
  userId: string;
  fullName: string;
  email: string;
  phoneWhatsapp: string | null;
  isActive: boolean;
  modalities: ModalityDto[];
}

export interface CreateTeacherRequest {
  fullName: string;
  email: string;
  cpf?: string | null;
  phoneWhatsapp?: string | null;
  password: string;
  modalityIds: string[];
}

export interface UpdateTeacherRequest {
  fullName: string;
  isActive: boolean;
  phoneWhatsapp?: string | null;
  modalityIds: string[];
}

export interface ComorbidityFlagDto {
  id: string;
  studentId: string;
  createdByUserId: string;
  title: string;
  description: string | null;
  severity: string;
  isActive: boolean;
  createdAtUtc: string;
}

export interface CreateComorbidityRequest {
  title: string;
  description?: string | null;
  severity: string;
}

export interface UpdateComorbidityRequest {
  title: string;
  description?: string | null;
  severity: string;
  isActive: boolean;
}

export interface GuardianInput {
  fullName: string;
  rg?: string | null;
  cpf?: string | null;
  email: string;
  phoneWhatsapp?: string | null;
  password?: string | null;
}

export interface ParqInput {
  q1HeartBp: boolean;
  q2ChestPain: boolean;
  q3Dizziness: boolean;
  q4BoneJoint: boolean;
  q5ContinuousMedication: boolean;
  q6HeartBpTreatment: boolean;
  q7SurgeryOrTreatment: boolean;
  q8OtherReason: boolean;
  location?: string | null;
}

export interface ParqFormDto extends ParqInput {
  id: string;
  hasPositiveAnswer: boolean;
  signedAtUtc: string;
}

export interface StudentModalitySummaryDto {
  id: string;
  name: string;
}

export interface StudentTeacherSummaryDto {
  id: string;
  fullName: string;
  email?: string | null;
  phoneWhatsapp?: string | null;
  modalities?: StudentModalitySummaryDto[] | null;
}

export interface UploadMedicalCertificateRequest {
  fileBase64: string;
  contentType: string;
}

export interface InvoiceDto {
  id: string;
  studentId: string;
  subscriptionId: string | null;
  externalChargeId: string | null;
  amountCents: number;
  paidAmountCents: number | null;
  dueDate: string;
  status: string;
  boletoUrl: string | null;
  boletoBarcode: string | null;
  pixCopyPaste: string | null;
  paidAtUtc: string | null;
  manualPaymentMethod: string | null;
  canceledReason: string | null;
  description?: string | null;
}

export interface StudentFinancialSummaryDto {
  isUpToDate: boolean;
  openInvoicesCount: number;
  overdueInvoicesCount: number;
  openInvoices: InvoiceDto[];
}

export interface StudentDetailDto {
  id: string;
  academyId: string;
  userId: string | null;
  guardianUserId: string | null;
  fullName: string;
  cpf: string | null;
  birthDate: string;
  sex: Sex;
  avatarUrl: string | null;
  resolvedAvatarUrl: string;
  addressJson: string | null;
  email: string | null;
  phone: string | null;
  enrollmentDate: string;
  planType: PlanType;
  paymentMethod: PaymentMethodPreference;
  otherModalityName: string | null;
  status: StudentStatus;
  medicalCertificateStatus: MedicalCertificateStatus;
  medicalCertificateUrl: string | null;
  medicalCertificateValidUntil: string | null;
  legacyPaperSigned: boolean;
  waiverAcceptedAtUtc: string | null;
  waiverIp: string | null;
  waiverStudentSignatureUrl: string | null;
  waiverGuardianSignatureUrl: string | null;
  lgpdConsentAcceptedAtUtc: string | null;
  lgpdConsentVersion: string | null;
  latestParq: ParqFormDto | null;
  modalityIds: string[];
  teacherIds: string[];
  medicalCertificatePresignedUrl?: string | null;
  modalities?: StudentModalitySummaryDto[] | null;
  teachers?: StudentTeacherSummaryDto[] | null;
  comorbidityFlags?: ComorbidityFlagDto[] | null;
  financialSummary?: StudentFinancialSummaryDto | null;
  invoices?: InvoiceDto[] | null;
  isUpToDate: boolean;
  openInvoicesCount: number;
  overdueInvoicesCount: number;
  openInvoices?: InvoiceDto[] | null;
  isExempt?: boolean;
}

export interface UpdateStudentRequest {
  fullName?: string | null;
  email?: string | null;
  phone?: string | null;
  birthDate?: string | null;
  sex?: Sex | null;
  planType?: PlanType | null;
  paymentMethod?: PaymentMethodPreference | null;
  isExempt?: boolean | null;
  modalityIds?: string[] | null;
}

export interface QuickCreateStudentRequest {
  fullName: string;
  cpf?: string | null;
  birthDate: string;
  sex: Sex;
  email?: string | null;
  phone?: string | null;
  isExempt?: boolean;
  modalityIds?: string[] | null;
  planId?: string | null;
  paymentMethod?: PaymentMethodPreference | null;
  dueDay?: number | null;
  discountCents?: number;
}

export interface QuickCreateStudentResponse {
  student: StudentDetailDto;
  temporaryPassword?: string | null;
}

export interface UpdateSubscriptionRequest {
  planId?: string | null;
  paymentMethod?: PaymentMethodPreference | null;
  dueDay?: number | null;
  discountCents?: number | null;
  creditCardToken?: string | null;
}

export interface CancelSubscriptionRequest {
  reason?: string | null;
  cancelOpenInvoices?: boolean;
}

export interface CreateStandaloneInvoiceRequest {
  studentId: string;
  amountCents: number;
  dueDate: string;
  paymentMethod: PaymentMethodPreference;
  description: string;
}

export type PaymentGatewayEnvironment = 'Sandbox' | 'Production';

export interface PaymentConfigAuditLogDto {
  id: string;
  changedByUserId: string;
  action: string;
  previousAccountSummary: string | null;
  newAccountSummary: string | null;
  createdAtUtc: string;
}

export interface AcademyPaymentConfigDto {
  isConfigured: boolean;
  usingGlobalFallback: boolean;
  provider: string;
  environment: PaymentGatewayEnvironment;
  apiKeyMasked: string | null;
  connectedAccountName: string | null;
  connectedAccountDocument: string | null;
  connectedWalletId: string | null;
  isActive: boolean;
  webhookUrl: string;
  webhookTokenMasked: string | null;
  lastTestedAtUtc: string | null;
  updatedAtUtc: string | null;
  auditLogs: PaymentConfigAuditLogDto[];
  revealedWebhookToken?: string | null;
}

export interface TestPaymentConfigRequest {
  environment: PaymentGatewayEnvironment;
  apiKey?: string | null;
}

export interface TestPaymentConfigResponse {
  isValid: boolean;
  accountName: string | null;
  maskedDocument: string | null;
  walletId: string | null;
  errorMessage?: string | null;
}

export interface UpsertPaymentConfigRequest {
  environment: PaymentGatewayEnvironment;
  apiKey: string;
  currentPassword: string;
}

export interface RotateWebhookTokenResponse {
  webhookUrl: string;
  webhookToken: string;
  webhookTokenMasked: string;
}

export type MemberProfileDto = StudentDetailDto;

export interface EnrollStudentRequest {
  fullName: string;
  cpf?: string | null;
  birthDate: string;
  sex: Sex;
  avatarUrl?: string | null;
  addressJson?: string | null;
  email?: string | null;
  phone?: string | null;
  password?: string | null;
  enrollmentDate?: string | null;
  planType: PlanType;
  paymentMethod: PaymentMethodPreference;
  modalityIds?: string[] | null;
  otherModalityName?: string | null;
  teacherIds?: string[] | null;
  guardian?: GuardianInput | null;
  parq?: ParqInput | null;
  legacyPaperSigned: boolean;
  waiverAccepted: boolean;
  waiverStudentSignatureBase64?: string | null;
  waiverGuardianSignatureBase64?: string | null;
  lgpdConsentAccepted: boolean;
  lgpdConsentVersion?: string | null;
}

export interface PlanDto {
  id: string;
  name: string;
  planType: PlanType;
  amountCents: number;
  finePercent: number;
  interestPercentMonth: number;
  isActive: boolean;
  createdAtUtc: string;
}

export interface CreatePlanRequest {
  name: string;
  planType: PlanType;
  amountCents: number;
  finePercent?: number | null;
  interestPercentMonth?: number | null;
}

export interface UpdatePlanRequest {
  name: string;
  planType: PlanType;
  amountCents: number;
  finePercent?: number | null;
  interestPercentMonth?: number | null;
  isActive?: boolean | null;
}

export interface SubscriptionDto {
  id: string;
  studentId: string;
  planId: string;
  paymentMethod: PaymentMethodPreference;
  externalSubscriptionId: string | null;
  amountCents: number;
  discountCents: number;
  netAmountCents: number;
  dueDay: number;
  finePercent: number;
  interestPercentMonth: number;
  status: string;
  createdAtUtc: string;
  initialInvoice?: InvoiceDto | null;
}

export interface CreateSubscriptionRequest {
  studentId: string;
  planId: string;
  paymentMethod: PaymentMethodPreference;
  discountCents: number;
  dueDay: number;
  firstDueDate?: string | null;
  creditCardToken?: string | null;
}

export interface ManualPayInvoiceRequest {
  paymentMethod: string;
  paidAmountCents?: number | null;
}

export interface WaiveInvoiceRequest {
  reason: string;
}

export interface BillingNotificationRuleDto {
  id: string;
  triggerType: string;
  daysOffset: number;
  templateName: string;
  isActive: boolean;
  messageTemplate?: string | null;
}

export interface UpsertNotificationRuleItem {
  triggerType: string;
  daysOffset: number;
  templateName: string;
  isActive: boolean;
  messageTemplate?: string | null;
}

export interface UpsertNotificationRulesRequest {
  rules: UpsertNotificationRuleItem[];
}

export interface NotificationLogDto {
  id: string;
  invoiceId: string;
  recipientPhone: string;
  triggerType: string;
  externalMessageId: string | null;
  status: string;
  errorMessage: string | null;
  sentAtUtc: string;
  updatedAtUtc: string | null;
}

export interface DashboardInvoiceItemDto {
  invoiceId: string;
  studentId: string;
  studentName: string;
  amountCents: number;
  dueDate: string;
  status: string;
}

export interface FinancialDashboardDto {
  year: number;
  month: number;
  expectedRevenueCents: number;
  receivedRevenueCents: number;
  overdueAmountCents: number;
  overdueStudentsCount: number;
  upcomingDueInvoices: DashboardInvoiceItemDto[];
  overdueInvoices: DashboardInvoiceItemDto[];
}

export interface ModalityCountDto {
  modalityName: string;
  studentCount: number;
}

export interface StudentsDashboardDto {
  activeStudentsCount: number;
  pausedStudentsCount: number;
  inactiveStudentsCount: number;
  pendingMedicalCertificateCount: number;
  studentsWithComorbiditiesCount: number;
  byModality: ModalityCountDto[];
}

export interface LgpdExportStudentDto {
  id: string;
  fullName: string;
  cpf: string | null;
  birthDate: string;
  sex: Sex;
  email: string | null;
  phone: string | null;
  addressJson: string | null;
  enrollmentDate: string;
  planType: PlanType;
  paymentMethod: PaymentMethodPreference;
  status: StudentStatus;
  otherModalityName: string | null;
  lgpdConsentAcceptedAtUtc: string | null;
  lgpdConsentVersion: string | null;
  waiverAcceptedAtUtc: string | null;
  medicalCertificateStatus: MedicalCertificateStatus;
  medicalCertificateValidUntil: string | null;
  inactivatedAtUtc: string | null;
  dataRetentionUntilUtc: string | null;
  anonymizedAtUtc: string | null;
}

export interface LgpdExportParqDto extends ParqInput {
  id: string;
  hasPositiveAnswer: boolean;
  signedAtUtc: string;
}

export interface LgpdExportComorbidityDto {
  id: string;
  title: string;
  description: string | null;
  severity: number | string;
  isActive: boolean;
  createdAtUtc: string;
}

export interface LgpdExportDto {
  exportedAtUtc: string;
  academyId: string;
  academyName: string;
  student: LgpdExportStudentDto;
  modalities: string[];
  parqForms: LgpdExportParqDto[];
  comorbidities: LgpdExportComorbidityDto[];
}
