import type {
  EnrollStudentRequest,
  GuardianInput,
  ParqInput,
  PaymentMethodPreference,
  PlanType,
  Sex,
} from '@/lib/api/types';

export const OFFICIAL_MODALITIES = [
  'Jiu-Jitsu',
  'Muay Thai',
  'Capoeira',
  'Kickboxing',
  'Boxe',
  'Crossfight',
  'Judô',
  'Karatê',
  'Taekwondo',
  'Funcional',
  'Defesa Pessoal',
] as const;

export const PLAN_TYPES: Extract<PlanType, string>[] = ['Mensal', 'Trimestral', 'Anual'];

export const PAYMENT_METHODS: Extract<PaymentMethodPreference, string>[] = [
  'BoletoBolix',
  'Pix',
  'CreditCardRecurring',
  'PosCard',
  'Cash',
];

export const LGPD_CONSENT_VERSION = '1.0';

export interface AddressFields {
  street: string;
  number: string;
  neighborhood: string;
  city: string;
  state: string;
  zip: string;
}

export interface GuardianFormFields {
  fullName: string;
  rg: string;
  cpf: string;
  email: string;
  phoneWhatsapp: string;
  password: string;
}

export interface ParqFormFields {
  q1HeartBp: boolean;
  q2ChestPain: boolean;
  q3Dizziness: boolean;
  q4BoneJoint: boolean;
  q5ContinuousMedication: boolean;
  q6HeartBpTreatment: boolean;
  q7SurgeryOrTreatment: boolean;
  q8OtherReason: boolean;
}

export interface EnrollmentFormData {
  fullName: string;
  cpf: string;
  birthDate: string;
  sex: Extract<Sex, string>;
  address: AddressFields;
  email: string;
  phone: string;
  password: string;
  selectedModalityIds: string[];
  selectedModalities: string[];
  hasOtherModality: boolean;
  otherModalityName: string;
  planType: Extract<PlanType, string>;
  paymentMethod: Extract<PaymentMethodPreference, string>;
  guardian: GuardianFormFields;
  parq: ParqFormFields;
  location: string;
  waiverAccepted: boolean;
  lgpdConsentAccepted: boolean;
  waiverStudentSignatureBase64: string | null;
  waiverGuardianSignatureBase64: string | null;
}

export function createInitialEnrollmentFormData(): EnrollmentFormData {
  return {
    fullName: '',
    cpf: '',
    birthDate: '',
    sex: 'M',
    address: {
      street: '',
      number: '',
      neighborhood: '',
      city: '',
      state: '',
      zip: '',
    },
    email: '',
    phone: '',
    password: '',
    selectedModalityIds: [],
    selectedModalities: [],
    hasOtherModality: false,
    otherModalityName: '',
    planType: 'Mensal',
    paymentMethod: 'Pix',
    guardian: {
      fullName: '',
      rg: '',
      cpf: '',
      email: '',
      phoneWhatsapp: '',
      password: '',
    },
    parq: {
      q1HeartBp: false,
      q2ChestPain: false,
      q3Dizziness: false,
      q4BoneJoint: false,
      q5ContinuousMedication: false,
      q6HeartBpTreatment: false,
      q7SurgeryOrTreatment: false,
      q8OtherReason: false,
    },
    location: '',
    waiverAccepted: false,
    lgpdConsentAccepted: false,
    waiverStudentSignatureBase64: null,
    waiverGuardianSignatureBase64: null,
  };
}

export function calculateAgeFromBirthDate(birthDate: string, referenceDate: Date = new Date()): number | null {
  if (!birthDate) {
    return null;
  }
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(birthDate.trim());
  if (!match) {
    return null;
  }

  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);

  if (month < 1 || month > 12 || day < 1 || day > 31) {
    return null;
  }

  let age = referenceDate.getFullYear() - year;
  const currentMonth = referenceDate.getMonth() + 1;
  const currentDay = referenceDate.getDate();

  if (currentMonth < month || (currentMonth === month && currentDay < day)) {
    age -= 1;
  }

  return age;
}

export function isMinorFromBirthDate(birthDate: string, referenceDate: Date = new Date()): boolean {
  const age = calculateAgeFromBirthDate(birthDate, referenceDate);
  return age !== null && age < 18;
}

export function hasAnyPositiveParqAnswer(parq: ParqFormFields): boolean {
  return (
    parq.q1HeartBp ||
    parq.q2ChestPain ||
    parq.q3Dizziness ||
    parq.q4BoneJoint ||
    parq.q5ContinuousMedication ||
    parq.q6HeartBpTreatment ||
    parq.q7SurgeryOrTreatment ||
    parq.q8OtherReason
  );
}

export function serializeAddressJson(address: AddressFields): string | null {
  const cleaned: AddressFields = {
    street: address.street.trim(),
    number: address.number.trim(),
    neighborhood: address.neighborhood.trim(),
    city: address.city.trim(),
    state: address.state.trim(),
    zip: address.zip.trim(),
  };

  const hasAnyValue = Object.values(cleaned).some((val) => val.length > 0);
  return hasAnyValue ? JSON.stringify(cleaned) : null;
}

export function buildEnrollStudentPayload(data: EnrollmentFormData): EnrollStudentRequest {
  const minor = isMinorFromBirthDate(data.birthDate);

  const combinedModalities: string[] = [...data.selectedModalities];
  if (data.hasOtherModality && data.otherModalityName.trim()) {
    combinedModalities.push(data.otherModalityName.trim());
  }

  const guardianPayload: GuardianInput | null = minor
    ? {
        fullName: data.guardian.fullName.trim(),
        rg: data.guardian.rg.trim() || null,
        cpf: data.guardian.cpf.trim() || null,
        email: data.guardian.email.trim(),
        phoneWhatsapp: data.guardian.phoneWhatsapp.trim() || null,
        password: data.guardian.password || null,
      }
    : null;

  const parqPayload: ParqInput = {
    q1HeartBp: data.parq.q1HeartBp,
    q2ChestPain: data.parq.q2ChestPain,
    q3Dizziness: data.parq.q3Dizziness,
    q4BoneJoint: data.parq.q4BoneJoint,
    q5ContinuousMedication: data.parq.q5ContinuousMedication,
    q6HeartBpTreatment: data.parq.q6HeartBpTreatment,
    q7SurgeryOrTreatment: data.parq.q7SurgeryOrTreatment,
    q8OtherReason: data.parq.q8OtherReason,
    location: data.location.trim() || null,
  };

  return {
    fullName: data.fullName.trim(),
    cpf: data.cpf.trim() || null,
    birthDate: data.birthDate,
    sex: data.sex,
    avatarUrl: null,
    addressJson: serializeAddressJson(data.address),
    email: data.email.trim() || null,
    phone: data.phone.trim() || null,
    password: minor ? null : data.password || null,
    enrollmentDate: null,
    planType: data.planType,
    paymentMethod: data.paymentMethod,
    modalityIds: data.selectedModalityIds.length > 0 ? data.selectedModalityIds : null,
    otherModalityName: combinedModalities.length > 0 ? combinedModalities.join(', ') : null,
    teacherIds: null,
    guardian: guardianPayload,
    parq: parqPayload,
    legacyPaperSigned: false,
    waiverAccepted: data.waiverAccepted,
    waiverStudentSignatureBase64: data.waiverStudentSignatureBase64,
    waiverGuardianSignatureBase64: minor ? data.waiverGuardianSignatureBase64 : null,
    lgpdConsentAccepted: data.lgpdConsentAccepted,
    lgpdConsentVersion: LGPD_CONSENT_VERSION,
  };
}
