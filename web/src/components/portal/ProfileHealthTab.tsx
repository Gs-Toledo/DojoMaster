'use client';

import React, { useRef, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  Divider,
  Grid,
  Stack,
  Typography,
} from '@mui/material';
import PictureAsPdfIcon from '@mui/icons-material/PictureAsPdf';
import UploadFileIcon from '@mui/icons-material/UploadFile';
import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { MemberProfileDto, UploadMedicalCertificateRequest } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import {
  formatPtBrDate,
  normalizeMedicalCertStatus,
  normalizePaymentMethod,
  normalizePlanType,
  normalizeStudentStatus,
  sanitizeFilenameSegment,
  triggerBlobDownload,
} from './formatters';

const MAX_CERT_BYTES = 5 * 1024 * 1024;

export interface ProfileHealthTabProps {
  profile: MemberProfileDto;
  onNotify: (message: string, severity?: 'success' | 'error' | 'info' | 'warning') => void;
  onProfileUpdated: () => void | Promise<void>;
}

function readFileAsBase64(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => {
      const result = typeof reader.result === 'string' ? reader.result : '';
      const commaIndex = result.indexOf(',');
      resolve(commaIndex >= 0 ? result.slice(commaIndex + 1) : result);
    };
    reader.onerror = () => reject(new Error('FILE_READ_ERROR'));
    reader.readAsDataURL(file);
  });
}

function getSeverityColor(severity: string): 'error' | 'warning' | 'info' | 'default' {
  switch (severity) {
    case 'Critical':
    case 'High':
      return 'error';
    case 'Attention':
    case 'Medium':
      return 'warning';
    case 'Info':
    case 'Low':
      return 'info';
    default:
      return 'default';
  }
}

function getMedCertColor(
  status: string
): 'default' | 'success' | 'warning' | 'error' | 'info' {
  switch (status) {
    case 'Approved':
      return 'success';
    case 'PendingUpload':
    case 'Rejected':
      return 'error';
    case 'PendingReview':
      return 'warning';
    default:
      return 'default';
  }
}

export function ProfileHealthTab({
  profile,
  onNotify,
  onProfileUpdated,
}: ProfileHealthTabProps) {
  const { t, translateApiError } = useI18n();
  const [isDownloadingPdf, setIsDownloadingPdf] = useState(false);
  const [isUploadingCert, setIsUploadingCert] = useState(false);
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const studentStatus = normalizeStudentStatus(profile.status);
  const medCertStatus = normalizeMedicalCertStatus(profile.medicalCertificateStatus);
  const planName = normalizePlanType(profile.planType);
  const paymentMethodName = normalizePaymentMethod(profile.paymentMethod);

  const canUploadMedicalCert =
    medCertStatus === 'PendingUpload' || medCertStatus === 'Rejected';
  const activeComorbidities = (profile.comorbidityFlags ?? []).filter((flag) => flag.isActive);

  const handleDownloadPdf = async () => {
    setIsDownloadingPdf(true);
    try {
      const blob = await apiClient.getBlob(`/api/students/${profile.id}/enrollment-pdf`);
      const filename = `ficha-${sanitizeFilenameSegment(profile.fullName)}.pdf`;
      triggerBlobDownload(blob, filename);
      onNotify(t('portal.health.pdfDownloaded'), 'success');
    } catch (err) {
      const message =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      onNotify(message, 'error');
    } finally {
      setIsDownloadingPdf(false);
    }
  };

  const handleFileChange = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file) {
      return;
    }

    if (file.size > MAX_CERT_BYTES) {
      onNotify(t('portal.health.uploadMedicalCertTooLarge'), 'error');
      return;
    }

    setIsUploadingCert(true);
    try {
      const fileBase64 = await readFileAsBase64(file);
      const body: UploadMedicalCertificateRequest = {
        fileBase64,
        contentType: file.type || 'application/pdf',
      };
      await apiClient.post(`/api/students/${profile.id}/medical-certificate`, body);
      onNotify(t('portal.health.uploadMedicalCertSuccess'), 'success');
      await onProfileUpdated();
    } catch (err) {
      const message =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      onNotify(message, 'error');
    } finally {
      setIsUploadingCert(false);
    }
  };

  const parqText = !profile.latestParq
    ? t('portal.health.parqNotFilled')
    : profile.latestParq.hasPositiveAnswer
      ? t('portal.health.parqPositive')
      : t('portal.health.parqNegative');

  return (
    <Stack spacing={3}>
      <Card variant="outlined">
        <CardContent>
          <Stack
            direction={{ xs: 'column', sm: 'row' }}
            justifyContent="space-between"
            alignItems={{ xs: 'flex-start', sm: 'center' }}
            spacing={2}
            sx={{ mb: 2 }}
          >
            <Stack direction="row" spacing={1.5} alignItems="center">
              <Typography variant="h6">{t('portal.health.personalSummaryTitle')}</Typography>
              <Chip
                size="small"
                color={studentStatus === 'Active' ? 'success' : studentStatus === 'Paused' ? 'warning' : 'default'}
                label={t(`common.status.${studentStatus.toLowerCase()}`)}
              />
            </Stack>

            <Button
              variant="contained"
              startIcon={<PictureAsPdfIcon />}
              disabled={isDownloadingPdf}
              onClick={handleDownloadPdf}
            >
              {isDownloadingPdf
                ? t('portal.health.downloadingPdf')
                : t('portal.health.downloadPdf')}
            </Button>
          </Stack>

          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 6, md: 4 }}>
              <Typography variant="caption" color="text.secondary">
                {t('portal.health.cpfLabel')}
              </Typography>
              <Typography variant="body2">
                {profile.cpf || t('portal.health.notInformed')}
              </Typography>
            </Grid>
            <Grid size={{ xs: 12, sm: 6, md: 4 }}>
              <Typography variant="caption" color="text.secondary">
                {t('portal.health.birthDateLabel')}
              </Typography>
              <Typography variant="body2">{formatPtBrDate(profile.birthDate)}</Typography>
            </Grid>
            <Grid size={{ xs: 12, sm: 6, md: 4 }}>
              <Typography variant="caption" color="text.secondary">
                {t('portal.health.enrollmentDateLabel')}
              </Typography>
              <Typography variant="body2">{formatPtBrDate(profile.enrollmentDate)}</Typography>
            </Grid>
            <Grid size={{ xs: 12, sm: 6, md: 4 }}>
              <Typography variant="caption" color="text.secondary">
                {t('portal.health.emailLabel')}
              </Typography>
              <Typography variant="body2">
                {profile.email || t('portal.health.notInformed')}
              </Typography>
            </Grid>
            <Grid size={{ xs: 12, sm: 6, md: 4 }}>
              <Typography variant="caption" color="text.secondary">
                {t('portal.health.phoneLabel')}
              </Typography>
              <Typography variant="body2">
                {profile.phone || t('portal.health.notInformed')}
              </Typography>
            </Grid>
            <Grid size={{ xs: 12, sm: 6, md: 4 }}>
              <Typography variant="caption" color="text.secondary">
                {t('portal.health.planLabel')}
              </Typography>
              <Typography variant="body2">
                {t(`enrollment.personal.plans.${planName}`)} ·{' '}
                {t(`enrollment.personal.paymentMethods.${paymentMethodName}`)}
              </Typography>
            </Grid>
          </Grid>

          <Divider sx={{ my: 2 }} />

          <Typography variant="subtitle2" sx={{ mb: 1 }}>
            {t('portal.health.modalitiesTitle')}
          </Typography>
          {profile.modalities && profile.modalities.length > 0 ? (
            <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
              {profile.modalities.map((mod) => (
                <Chip key={mod.id} label={mod.name} size="small" color="primary" variant="outlined" />
              ))}
              {profile.otherModalityName && (
                <Chip label={profile.otherModalityName} size="small" variant="outlined" />
              )}
            </Stack>
          ) : (
            <Typography variant="body2" color="text.secondary">
              {t('portal.health.noModalities')}
            </Typography>
          )}
        </CardContent>
      </Card>

      <Card variant="outlined">
        <CardContent>
          <Stack spacing={2}>
            <Typography variant="h6">{t('portal.health.healthTitle')}</Typography>

            <Box>
              <Typography variant="caption" color="text.secondary" display="block">
                {t('portal.health.parqLabel')}
              </Typography>
              <Typography variant="body2" fontWeight={500}>
                {parqText}
              </Typography>
            </Box>

            <Box>
              <Stack direction="row" spacing={1.5} alignItems="center" flexWrap="wrap" useFlexGap>
                <Typography variant="subtitle2">{t('portal.health.medicalCertTitle')}:</Typography>
                <Chip
                  size="small"
                  color={getMedCertColor(medCertStatus)}
                  label={t(`portal.health.medicalCertStatus.${medCertStatus}`)}
                />
                {profile.medicalCertificateValidUntil && (
                  <Typography variant="caption" color="text.secondary">
                    {t('portal.health.medicalCertValidUntil', {
                      date: formatPtBrDate(profile.medicalCertificateValidUntil),
                    })}
                  </Typography>
                )}
              </Stack>

              {canUploadMedicalCert && (
                <Box sx={{ mt: 1.5 }}>
                  <input
                    ref={fileInputRef}
                    type="file"
                    accept=".pdf,image/png,image/jpeg,image/webp"
                    hidden
                    onChange={handleFileChange}
                    data-testid="medical-cert-file-input"
                  />
                  <Button
                    variant="outlined"
                    startIcon={<UploadFileIcon />}
                    disabled={isUploadingCert}
                    onClick={() => fileInputRef.current?.click()}
                  >
                    {isUploadingCert
                      ? t('portal.health.uploadingMedicalCert')
                      : t('portal.health.uploadMedicalCert')}
                  </Button>
                  <Typography variant="caption" color="text.secondary" display="block" sx={{ mt: 0.5 }}>
                    {t('portal.health.uploadMedicalCertHint')}
                  </Typography>
                </Box>
              )}
            </Box>

            <Divider />

            <Box>
              <Typography variant="subtitle2" sx={{ mb: 1 }}>
                {t('portal.health.comorbiditiesTitle')}
              </Typography>
              {activeComorbidities.length === 0 ? (
                <Typography variant="body2" color="text.secondary">
                  {t('portal.health.noComorbidities')}
                </Typography>
              ) : (
                <Stack spacing={1}>
                  {activeComorbidities.map((flag) => (
                    <Alert
                      key={flag.id}
                      severity={getSeverityColor(flag.severity) === 'default' ? 'info' : getSeverityColor(flag.severity) as 'error' | 'warning' | 'info'}
                      icon={<WarningAmberIcon fontSize="inherit" />}
                    >
                      <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                        <Typography variant="subtitle2" fontWeight={700}>
                          {flag.title}
                        </Typography>
                        <Chip
                          size="small"
                          color={getSeverityColor(flag.severity)}
                          label={flag.severity}
                        />
                      </Stack>
                      {flag.description && (
                        <Typography variant="body2">{flag.description}</Typography>
                      )}
                    </Alert>
                  ))}
                </Stack>
              )}
            </Box>
          </Stack>
        </CardContent>
      </Card>
    </Stack>
  );
}
