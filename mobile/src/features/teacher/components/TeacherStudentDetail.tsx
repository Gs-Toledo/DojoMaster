import React, { useMemo, useState } from 'react';
import { RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { Button, Card, Chip, Divider, Snackbar, Text, useTheme } from 'react-native-paper';
import { useRouter } from 'expo-router';
import { ApiClientError } from '@dojomaster/shared/client';
import { formatCurrencyBrl, formatDateBr } from '@dojomaster/shared/formatters';
import { translate, translateApiError } from '@dojomaster/shared/i18n';
import type { ComorbidityFlagDto, MedicalCertificateStatus } from '@dojomaster/shared/types';
import { downloadAndSharePdf } from '@/adapters/deviceActions';
import { SeverityBadge } from '@/components/ui/SeverityBadge';
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/StateViews';
import { StatusChip, type StatusChipTone } from '@/components/ui/StatusChip';
import {
  useComorbidityMutations,
  useStudentDetailQuery,
} from '@/features/teacher/hooks/useTeacherQueries';
import {
  getStudentOpenInvoicesCount,
  getStudentOverdueCount,
} from '@/features/teacher/utils/studentFilters';
import { useAuth } from '@/providers/AuthContext';
import { ComorbidityModal, type ComorbidityFormValues } from './ComorbidityModal';

export interface TeacherStudentDetailProps {
  studentId: string;
  onBack?: () => void;
}

const MED_CERT_STATUS_MAP: Record<number, string> = {
  0: 'NotRequired',
  1: 'PendingUpload',
  2: 'PendingReview',
  3: 'Approved',
  4: 'Rejected',
};

function normalizeMedCertStatus(status: MedicalCertificateStatus): string {
  if (typeof status === 'number') {
    return MED_CERT_STATUS_MAP[status] ?? 'NotRequired';
  }
  return status || 'NotRequired';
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

function resolveErrorMessage(err: unknown): string {
  if (err instanceof ApiClientError) {
    return translateApiError(err.errorCode, err.apiMessage);
  }
  return translate('errors.UNKNOWN_ERROR');
}

function buildPdfFilename(fullName: string): string {
  const cleaned = fullName.trim().toLowerCase().replaceAll(/[^a-z0-9]+/g, '-');
  let start = 0;
  let end = cleaned.length;
  while (start < end && cleaned.codePointAt(start) === 45) {
    start += 1;
  }
  while (end > start && cleaned.codePointAt(end - 1) === 45) {
    end -= 1;
  }
  const slug = cleaned.slice(start, end) || 'aluno';
  return `ficha-${slug}.pdf`;
}

export function TeacherStudentDetail({
  studentId,
  onBack,
}: Readonly<TeacherStudentDetailProps>) {
  const theme = useTheme();
  const router = useRouter();
  const { apiClient, tokenStorage } = useAuth();
  const { data: student, isLoading, isRefetching, error, refetch } =
    useStudentDetailQuery(studentId);
  const { createMutation, updateMutation, deleteMutation } = useComorbidityMutations(studentId);

  const [modalVisible, setModalVisible] = useState(false);
  const [editingFlag, setEditingFlag] = useState<ComorbidityFlagDto | null>(null);
  const [isDownloadingPdf, setIsDownloadingPdf] = useState(false);
  const [snackbarMessage, setSnackbarMessage] = useState<string | null>(null);

  const errorMessage = useMemo(() => (error ? resolveErrorMessage(error) : null), [error]);

  const handleBack = () => {
    if (onBack) {
      onBack();
      return;
    }
    router.back();
  };

  const handleOpenCreate = () => {
    setEditingFlag(null);
    setModalVisible(true);
  };

  const handleOpenEdit = (flag: ComorbidityFlagDto) => {
    setEditingFlag(flag);
    setModalVisible(true);
  };

  const handleSubmitComorbidity = async (values: ComorbidityFormValues) => {
    try {
      if (editingFlag) {
        await updateMutation.mutateAsync({
          flagId: editingFlag.id,
          payload: {
            title: values.title,
            description: values.description,
            severity: values.severity,
            isActive: values.isActive,
          },
        });
      } else {
        await createMutation.mutateAsync({
          title: values.title,
          description: values.description,
          severity: values.severity,
        });
      }
      setModalVisible(false);
      setEditingFlag(null);
      setSnackbarMessage(translate('teacher.drawer.comorbiditySaved'));
    } catch (err) {
      setSnackbarMessage(resolveErrorMessage(err));
    }
  };

  const handleDeleteComorbidity = async (flagId: string) => {
    try {
      await deleteMutation.mutateAsync(flagId);
      setSnackbarMessage(translate('teacher.drawer.comorbidityRemoved'));
    } catch (err) {
      setSnackbarMessage(resolveErrorMessage(err));
    }
  };

  const handleDownloadPdf = async () => {
    if (!student) {
      return;
    }
    setIsDownloadingPdf(true);
    try {
      const pdfUrl = apiClient.getEnrollmentPdfUrl(student.id);
      const accessToken = await tokenStorage.getAccessToken();
      await downloadAndSharePdf(pdfUrl, buildPdfFilename(student.fullName), accessToken);
      setSnackbarMessage(translate('portal.health.pdfDownloaded'));
    } catch {
      setSnackbarMessage(translate('mobile.pdfShareError'));
    } finally {
      setIsDownloadingPdf(false);
    }
  };

  if (isLoading) {
    return <LoadingState />;
  }

  if (errorMessage) {
    return <ErrorState message={errorMessage} onRetry={() => void refetch()} />;
  }

  if (!student) {
    return <EmptyState title={translate('errors.STUDENT_NOT_FOUND')} />;
  }

  const medCertStatus = normalizeMedCertStatus(student.medicalCertificateStatus);
  const overdueCount = getStudentOverdueCount(student);
  const openCount = getStudentOpenInvoicesCount(student);
  const openInvoices = student.financialSummary?.openInvoices ?? student.openInvoices ?? [];
  const activeComorbidities = (student.comorbidityFlags ?? []).filter((flag) => flag.isActive);
  const isSavingComorbidity = createMutation.isPending || updateMutation.isPending;

  return (
    <View style={[styles.root, { backgroundColor: theme.colors.background }]}>
      <ScrollView
        contentContainerStyle={styles.scrollContent}
        refreshControl={
          <RefreshControl
            refreshing={isRefetching}
            onRefresh={() => void refetch()}
            colors={[theme.colors.primary]}
          />
        }
      >
        <View style={styles.topBar}>
          <Button mode="text" compact onPress={handleBack} testID="button-back">
            {translate('common.back')}
          </Button>
          <Text variant="titleMedium" style={styles.topBarTitle}>
            {translate('teacher.drawer.title')}
          </Text>
        </View>

        <Card mode="outlined" style={styles.card}>
          <Card.Content style={styles.cardContent}>
            <View style={styles.rowBetween}>
              <Text variant="headlineSmall" style={styles.studentName}>
                {student.fullName}
              </Text>
              {overdueCount > 0 ? (
                <StatusChip
                  label={translate('teacher.table.overdueInvoicesCount', { count: overdueCount })}
                  tone="error"
                />
              ) : openCount > 0 ? (
                <StatusChip
                  label={translate('teacher.table.openInvoicesCount', { count: openCount })}
                  tone="warning"
                />
              ) : (
                <StatusChip label={translate('portal.upToDate')} tone="success" />
              )}
            </View>

            <View style={styles.infoBlock}>
              <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                {`${translate('portal.health.birthDateLabel')}: ${formatDateBr(student.birthDate)}`}
              </Text>
              <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                {`${translate('portal.health.phoneLabel')}: ${student.phone || translate('portal.health.notInformed')}`}
              </Text>
            </View>

            <View style={styles.rowBetween}>
              <Text variant="labelMedium">{translate('portal.health.medicalCertTitle')}</Text>
              <StatusChip
                label={translate(`portal.health.medicalCertStatus.${medCertStatus}`)}
                tone={getMedCertTone(medCertStatus)}
              />
            </View>

            {student.modalities && student.modalities.length > 0 ? (
              <View style={styles.chipsRow}>
                {student.modalities.map((modality) => (
                  <Chip key={modality.id} compact mode="outlined">
                    {modality.name}
                  </Chip>
                ))}
              </View>
            ) : null}

            <Button
              mode="outlined"
              icon="file-pdf-box"
              loading={isDownloadingPdf}
              disabled={isDownloadingPdf}
              onPress={() => void handleDownloadPdf()}
              testID="button-download-pdf"
            >
              {isDownloadingPdf
                ? translate('teacher.drawer.downloadingPdf')
                : translate('teacher.drawer.downloadPdf')}
            </Button>
          </Card.Content>
        </Card>

        <Card mode="outlined" style={styles.card}>
          <Card.Content style={styles.cardContent}>
            <View style={styles.rowBetween}>
              <Text variant="titleMedium" style={styles.sectionTitle}>
                {translate('teacher.drawer.comorbiditiesTitle')}
              </Text>
              <Button
                mode="contained"
                compact
                onPress={handleOpenCreate}
                testID="button-add-comorbidity"
              >
                {translate('teacher.drawer.addComorbidity')}
              </Button>
            </View>

            {activeComorbidities.length === 0 ? (
              <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                {translate('teacher.drawer.noComorbidities')}
              </Text>
            ) : (
              <View style={styles.comorbiditiesList}>
                {activeComorbidities.map((flag) => (
                  <Card
                    key={flag.id}
                    mode="contained"
                    style={styles.comorbidityCard}
                    testID={`comorbidity-item-${flag.id}`}
                  >
                    <Card.Content style={styles.comorbidityContent}>
                      <View style={styles.rowBetween}>
                        <Text variant="titleSmall" style={styles.comorbidityTitle}>
                          {flag.title}
                        </Text>
                        <SeverityBadge
                          severity={flag.severity}
                          testID={`comorbidity-severity-${flag.id}`}
                        />
                      </View>
                      {flag.description ? (
                        <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                          {flag.description}
                        </Text>
                      ) : null}
                      <Text variant="labelSmall" style={{ color: theme.colors.onSurfaceVariant }}>
                        {formatDateBr(flag.createdAtUtc)}
                      </Text>
                      <View style={styles.comorbidityActions}>
                        <Button
                          mode="text"
                          compact
                          onPress={() => handleOpenEdit(flag)}
                          testID={`button-edit-comorbidity-${flag.id}`}
                        >
                          {translate('common.edit')}
                        </Button>
                        <Button
                          mode="text"
                          compact
                          textColor={theme.colors.error}
                          disabled={deleteMutation.isPending}
                          onPress={() => void handleDeleteComorbidity(flag.id)}
                          testID={`button-delete-comorbidity-${flag.id}`}
                        >
                          {translate('common.delete')}
                        </Button>
                      </View>
                    </Card.Content>
                  </Card>
                ))}
              </View>
            )}
          </Card.Content>
        </Card>

        <Card mode="outlined" style={styles.card}>
          <Card.Content style={styles.cardContent}>
            <Text variant="titleMedium" style={styles.sectionTitle}>
              {translate('teacher.drawer.openInvoicesTitle')}
            </Text>
            {openInvoices.length === 0 ? (
              <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
                {translate('teacher.drawer.noOpenInvoices')}
              </Text>
            ) : (
              <View style={styles.invoicesList}>
                {openInvoices.map((invoice, index) => (
                  <View key={invoice.id} style={styles.invoiceRow}>
                    {index > 0 ? <Divider /> : null}
                    <View style={styles.rowBetween}>
                      <Text variant="bodyMedium">{formatDateBr(invoice.dueDate)}</Text>
                      <Text variant="bodyMedium" style={styles.invoiceAmount}>
                        {formatCurrencyBrl(invoice.amountCents)}
                      </Text>
                    </View>
                  </View>
                ))}
              </View>
            )}
          </Card.Content>
        </Card>
      </ScrollView>

      <ComorbidityModal
        visible={modalVisible}
        initialFlag={editingFlag}
        isSubmitting={isSavingComorbidity}
        onDismiss={() => {
          setModalVisible(false);
          setEditingFlag(null);
        }}
        onSubmit={handleSubmitComorbidity}
      />

      <Snackbar
        visible={Boolean(snackbarMessage)}
        onDismiss={() => setSnackbarMessage(null)}
        duration={3500}
        testID="teacher-detail-snackbar"
      >
        {snackbarMessage ?? ''}
      </Snackbar>
    </View>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
  },
  scrollContent: {
    padding: 16,
    gap: 16,
    paddingBottom: 48,
  },
  topBar: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
  },
  topBarTitle: {
    fontWeight: '700',
  },
  card: {
    borderRadius: 12,
  },
  cardContent: {
    gap: 12,
  },
  rowBetween: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: 8,
  },
  studentName: {
    fontWeight: '700',
    flex: 1,
  },
  sectionTitle: {
    fontWeight: '700',
    flex: 1,
  },
  infoBlock: {
    gap: 4,
  },
  chipsRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 6,
  },
  comorbiditiesList: {
    gap: 10,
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
  comorbidityActions: {
    flexDirection: 'row',
    justifyContent: 'flex-end',
    gap: 4,
  },
  invoicesList: {
    gap: 8,
  },
  invoiceRow: {
    gap: 8,
  },
  invoiceAmount: {
    fontWeight: '700',
  },
});
