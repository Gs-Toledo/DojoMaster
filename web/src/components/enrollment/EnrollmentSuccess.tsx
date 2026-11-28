'use client';

import React from 'react';
import Link from 'next/link';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import LoginIcon from '@mui/icons-material/Login';
import MedicalInformationIcon from '@mui/icons-material/MedicalInformation';
import Alert from '@mui/material/Alert';
import AlertTitle from '@mui/material/AlertTitle';
import Button from '@mui/material/Button';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';
import type { StudentDetailDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';

export interface EnrollmentSuccessProps {
  student: StudentDetailDto;
  academyName: string;
}

export function EnrollmentSuccess({ student, academyName }: EnrollmentSuccessProps) {
  const { t } = useI18n();
  const requiresMedicalCert =
    student.medicalCertificateStatus === 'PendingUpload' ||
    student.medicalCertificateStatus === 1;

  return (
    <Stack spacing={3} alignItems="center" textAlign="center" sx={{ py: 3 }}>
      <CheckCircleIcon color="success" sx={{ fontSize: 64 }} />

      <Stack spacing={1}>
        <Typography variant="h5" component="h2" fontWeight={700}>
          {t('enrollment.successTitle')}
        </Typography>
        <Typography variant="body1" color="text.secondary">
          {t('enrollment.successDescription', {
            studentName: student.fullName,
            academyName,
          })}
        </Typography>
      </Stack>

      {requiresMedicalCert && (
        <Alert
          severity="warning"
          icon={<MedicalInformationIcon />}
          sx={{ textAlign: 'left', width: '100%' }}
          data-testid="success-medical-cert-reminder"
        >
          <AlertTitle>{t('enrollment.successMedicalCertTitle')}</AlertTitle>
          {t('enrollment.successMedicalCertBody')}
        </Alert>
      )}

      <Button
        component={Link}
        href="/login"
        variant="contained"
        size="large"
        startIcon={<LoginIcon />}
      >
        {t('enrollment.goToLogin')}
      </Button>
    </Stack>
  );
}
