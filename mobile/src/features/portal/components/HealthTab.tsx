import React, { useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { Button, Card, Chip, Divider, Text, useTheme } from 'react-native-paper';
import { ApiClientError } from '@dojomaster/shared/client';
import { formatDateBr } from '@dojomaster/shared/formatters';
import { translate, translateApiError } from '@dojomaster/shared/i18n';
import type {
  MedicalCertificateStatus,
  MemberProfileDto,
  PaymentMethodPreference,
  PlanType,
  StudentStatus,
} from '@dojomaster/shared/types';
import { downloadAndSharePdf, pickCertificateFile } from '@/adapters/deviceActions';
import { SeverityBadge } from '@/components/ui/SeverityBadge';
import { StatusChip, type StatusChipTone } from '@/components/ui/StatusChip';
import { useUploadMedicalCertificateMutation } from '@/features/portal/hooks/useMemberPortal';
import { useAuth } from '@/providers/AuthContext';

export interface HealthTabProps {
  profile: MemberProfileDto;
  onNotify: (message: string) => void;
}

const STUDENT_STATUS_MAP: Record<number, string> = {
  0: 'Active',
  1: 'Paused',
  2: 'Inactive',
  3: 'Anonymized',
};

const MED_CERT_STATUS_MAP: Record<number, string> = {
  0: 'NotRequired',
  1: 'PendingUpload',
  2: 'PendingReview',
  3: 'Approved',
  4: 'Rejected',
};

const PLAN_TYPE_MAP: Record<number, string> = {
  0: 'Mensal',
  1: 'Trimestral',
  2: 'Anual',
};

const PAYMENT_METHOD_MAP: Record<number, string> = {
  0: 'BoletoBolix',
  1: 'Pix',
  2: 'CreditCardRecurring',
  3: 'PosCard',
  4: 'Cash',
};

function normalizeEnum(value: number | string, map: Record<number, string>, fallback: string): string {
  if (typeof value === 'number') {
    return map[value] ?? fallback;
  }
  return value || fallback;
}

function getStudentStatusTone(status: string): StatusChipTone {
  if (status === 'Active') {
    return 'success';
  }
  if (status === 'Paused') {
    return 'warning';
  }
  return 'neutral';
}

function getMedCertTone(status: string): StatusChipTone {
  switch (status) {
    case 'Approved':
      return 'success';
    case 'PendingUpload':
    case 'Rejected':
      return 'error';
    case 'PendingReview':
      return 'warning';
    default:
      return 'neutral';
  }
}

function resolveParqLabel(profile: MemberProfileDto): string {
  if (!profile.latestParq) {
    return translate('portal.health.parqNotFilled');
  }
  return profile.latestParq.hasPositiveAnswer
    ? translate('portal.health.parqPositive')
    : translate('portal.health.parqNegative');
}

function trimHyphens(value: string): string {
  let start = 0;
  let end = value.length;
  while (start < end && value.codePointAt(start) === 45) {
    start += 1;
  }
  while (end > start && value.codePointAt(end - 1) === 45) {
    end -= 1;
  }
  return value.slice(start, end);
}

function buildPdfFilename(fullName: string): string {
  const slug = trimHyphens(fullName.trim().toLowerCase().replaceAll(/[^a-z0-9]+/g, '-'));
  return `ficha-${slug || 'aluno'}.pdf`;
}

function getUploadErrorMessage(err: unknown): string {
  if (err instanceof ApiClientError) {
    return translateApiError(err.errorCode, err.apiMessage);
  }
  if (err instanceof Error) {
    if (err.message === 'INVALID_MIME_TYPE') {
      return translate('mobile.invalidFileType');
    }
    if (err.message === 'FILE_TOO_LARGE') {
      return translate('portal.health.uploadMedicalCertTooLarge');
    }
  }
  return translate('errors.UNKNOWN_ERROR');
}

interface InfoRowProps {
  label: string;
  value: string;
}

function InfoRow({ label, value }: Readonly<InfoRowProps>) {
  const theme = useTheme();
  return (
    <View style={styles.infoRow}>
      <Text variant="labelSmall" style={{ color: theme.colors.onSurfaceVariant }}>
        {label}
      </Text>
      <Text variant="bodyMedium">{value}</Text>
    </View>
  );
}

export function HealthTab({ profile, onNotify }: Readonly<HealthTabProps>) {
  const theme = useTheme();
  const { apiClient, tokenStorage } = useAuth();
  const uploadMutation = useUploadMedicalCertificateMutation();
  const [isDownloadingPdf, setIsDownloadingPdf] = useState(false);

  const studentStatus = normalizeEnum(profile.status as StudentStatus, STUDENT_STATUS_MAP, 'Active');
  const medCertStatus = normalizeEnum(
    profile.medicalCertificateStatus as MedicalCertificateStatus,
    MED_CERT_STATUS_MAP,
    'NotRequired'
  );
  const planName = normalizeEnum(profile.planType as PlanType, PLAN_TYPE_MAP, 'Mensal');
  const paymentMethodName = normalizeEnum(
    profile.paymentMethod as PaymentMethodPreference,
    PAYMENT_METHOD_MAP,
    'Pix'
  );

  const canUploadMedicalCert =
    medCertStatus === 'PendingUpload' || medCertStatus === 'Rejected';
  const activeComorbidities = (profile.comorbidityFlags ?? []).filter((flag) => flag.isActive);
  const notInformed = translate('portal.health.notInformed');
  const planDisplay = translate(`enrollment.personal.plans.${planName}`);
  const paymentDisplay = translate(`enrollment.personal.paymentMethods.${paymentMethodName}`);
  const planAndPaymentValue = `${planDisplay} · ${paymentDisplay}`;

  const handleDownloadPdf = async () => {
    setIsDownloadingPdf(true);
    try {
      const pdfUrl = apiClient.getEnrollmentPdfUrl(profile.id);
      const accessToken = await tokenStorage.getAccessToken();
      await downloadAndSharePdf(pdfUrl, buildPdfFilename(profile.fullName), accessToken);
      onNotify(translate('portal.health.pdfDownloaded'));
    } catch {
      onNotify(translate('mobile.pdfShareError'));
    } finally {
      setIsDownloadingPdf(false);
    }
  };

  const handleUploadCertificate = async () => {
    try {
      const picked = await pickCertificateFile();
      if (!picked) {
        return;
      }

      await uploadMutation.mutateAsync({
        studentId: profile.id,
        payload: {
          fileBase64: picked.base64,
          contentType: picked.contentType,
        },
      });
      onNotify(translate('portal.health.uploadMedicalCertSuccess'));
    } catch (err) {
      onNotify(getUploadErrorMessage(err));
    }
  };

  return (
    <View style={styles.container} testID="health-tab">
      <Card mode="outlined" style={styles.card}>
        <Card.Content style={styles.cardContent}>
          <View style={styles.headerRow}>
            <Text variant="titleMedium" style={styles.sectionTitle}>
              {translate('portal.health.personalSummaryTitle')}
            </Text>
            <StatusChip
              label={translate(`common.status.${studentStatus.toLowerCase()}`)}
              tone={getStudentStatusTone(studentStatus)}
            />
          </View>

          <Button
            mode="contained"
            icon="file-pdf-box"
            loading={isDownloadingPdf}
            disabled={isDownloadingPdf}
            onPress={handleDownloadPdf}
            testID="button-download-pdf"
          >
            {isDownloadingPdf
              ? translate('portal.health.downloadingPdf')
              : translate('portal.health.downloadPdf')}
          </Button>

          <View style={styles.infoGrid}>
            <InfoRow label={translate('portal.health.cpfLabel')} value={profile.cpf || notInformed} />
            <InfoRow
              label={translate('portal.health.birthDateLabel')}
              value={formatDateBr(profile.birthDate)}
            />
            <InfoRow
              label={translate('portal.health.enrollmentDateLabel')}
              value={formatDateBr(profile.enrollmentDate)}
            />
            <InfoRow
              label={translate('portal.health.emailLabel')}
              value={profile.email || notInformed}
            />
            <InfoRow
              label={translate('portal.health.phoneLabel')}
              value={profile.phone || notInformed}
            />
            <InfoRow
              label={translate('portal.health.planLabel')}
              value={planAndPaymentValue}
            />
          </View>

          <Divider />

          <View style={styles.block}>
            <Text variant="titleSmall">{translate('portal.health.modalitiesTitle')}</Text>
            {profile.modalities && profile.modalities.length > 0 ? (
              <View style={styles.chipsRow}>
                {profile.modalities.map((mod) => (
                  <Chip key={mod.id} compact mode="outlined">
                    {mod.name}
                  </Chip>
                ))}
                {profile.otherModalityName ? (
                  <Chip compact mode="outlined">
                    {profile.otherModalityName}
                  </Chip>
                ) : null}
              </View>
            ) : (
              <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                {translate('portal.health.noModalities')}
              </Text>
            )}
          </View>
        </Card.Content>
      </Card>

      <Card mode="outlined" style={styles.card}>
        <Card.Content style={styles.cardContent}>
          <Text variant="titleMedium" style={styles.sectionTitle}>
            {translate('portal.health.healthTitle')}
          </Text>

          <InfoRow label={translate('portal.health.parqLabel')} value={resolveParqLabel(profile)} />

          <View style={styles.block}>
            <View style={styles.headerRow}>
              <Text variant="titleSmall">{translate('portal.health.medicalCertTitle')}</Text>
              <StatusChip
                label={translate(`portal.health.medicalCertStatus.${medCertStatus}`)}
                tone={getMedCertTone(medCertStatus)}
                testID="medical-cert-status-chip"
              />
            </View>

            {profile.medicalCertificateValidUntil ? (
              <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                {translate('portal.health.medicalCertValidUntil', {
                  date: formatDateBr(profile.medicalCertificateValidUntil),
                })}
              </Text>
            ) : null}

            {canUploadMedicalCert ? (
              <View style={styles.uploadBlock}>
                <Button
                  mode="outlined"
                  icon="file-upload-outline"
                  loading={uploadMutation.isPending}
                  disabled={uploadMutation.isPending}
                  onPress={handleUploadCertificate}
                  testID="button-upload-certificate"
                >
                  {uploadMutation.isPending
                    ? translate('portal.health.uploadingMedicalCert')
                    : translate('portal.health.uploadMedicalCert')}
                </Button>
                <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                  {translate('portal.health.uploadMedicalCertHint')}
                </Text>
              </View>
            ) : null}
          </View>

          <Divider />

          <View style={styles.block}>
            <Text variant="titleSmall">{translate('portal.health.comorbiditiesTitle')}</Text>
            {activeComorbidities.length === 0 ? (
              <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                {translate('portal.health.noComorbidities')}
              </Text>
            ) : (
              <View style={styles.comorbiditiesList}>
                {activeComorbidities.map((flag) => (
                  <Card
                    key={flag.id}
                    mode="contained"
                    style={styles.comorbidityCard}
                    testID={`comorbidity-${flag.id}`}
                  >
                    <Card.Content style={styles.comorbidityContent}>
                      <View style={styles.headerRow}>
                        <Text variant="titleSmall" style={styles.comorbidityTitle}>
                          {flag.title}
                        </Text>
                        <SeverityBadge severity={flag.severity} />
                      </View>
                      {flag.description ? (
                        <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                          {flag.description}
                        </Text>
                      ) : null}
                    </Card.Content>
                  </Card>
                ))}
              </View>
            )}
          </View>
        </Card.Content>
      </Card>
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    gap: 12,
  },
  card: {
    borderRadius: 12,
  },
  cardContent: {
    gap: 12,
  },
  headerRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: 8,
  },
  sectionTitle: {
    fontWeight: '700',
  },
  infoGrid: {
    gap: 8,
  },
  infoRow: {
    gap: 2,
  },
  block: {
    gap: 8,
  },
  chipsRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 6,
  },
  uploadBlock: {
    gap: 6,
    marginTop: 4,
  },
  comorbiditiesList: {
    gap: 8,
  },
  comorbidityCard: {
    borderRadius: 8,
  },
  comorbidityContent: {
    gap: 6,
  },
  comorbidityTitle: {
    fontWeight: '700',
    flex: 1,
  },
});
