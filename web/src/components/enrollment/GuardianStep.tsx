'use client';

import React from 'react';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import FamilyRestroomIcon from '@mui/icons-material/FamilyRestroom';
import Alert from '@mui/material/Alert';
import AlertTitle from '@mui/material/AlertTitle';
import Grid from '@mui/material/Grid';
import Paper from '@mui/material/Paper';
import Stack from '@mui/material/Stack';
import TextField from '@mui/material/TextField';
import Typography from '@mui/material/Typography';
import { useI18n } from '@/lib/i18n';
import {
  type EnrollmentFormData,
  calculateAgeFromBirthDate,
  isMinorFromBirthDate,
} from './types';

export interface GuardianStepProps {
  data: EnrollmentFormData;
  onChange: (updater: (prev: EnrollmentFormData) => EnrollmentFormData) => void;
}

export function GuardianStep({ data, onChange }: GuardianStepProps) {
  const { t } = useI18n();
  const age = calculateAgeFromBirthDate(data.birthDate);
  const isMinor = isMinorFromBirthDate(data.birthDate);

  if (!isMinor) {
    return (
      <Stack spacing={2.5}>
        <Alert severity="success" icon={<CheckCircleOutlineIcon />}>
          <AlertTitle>{t('enrollment.guardian.adultTitle')}</AlertTitle>
          <Typography variant="body2">{t('enrollment.guardian.adultMessage')}</Typography>
          <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.5 }}>
            {t('enrollment.guardian.adultHint')}
          </Typography>
        </Alert>
      </Stack>
    );
  }

  const declarationText = t('enrollment.guardian.declarationBody', {
    guardianName: data.guardian.fullName.trim() || '______________________________',
    guardianRg: data.guardian.rg.trim() || '_______________',
    guardianCpf: data.guardian.cpf.trim() || '__________________',
    studentName: data.fullName.trim() || '______________________________',
  });

  return (
    <Stack spacing={3}>
      <Alert severity="info" icon={<FamilyRestroomIcon />}>
        {t('enrollment.guardian.minorNotice', { age: age ?? 0 })}
      </Alert>

      <Paper variant="outlined" sx={{ p: 2.5, bgcolor: 'grey.50' }}>
        <Typography variant="subtitle1" fontWeight={700} gutterBottom>
          {t('enrollment.guardian.declarationTitle')}
        </Typography>
        <Typography variant="body2" sx={{ lineHeight: 1.6 }}>
          {declarationText}
        </Typography>
      </Paper>

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, md: 6 }}>
          <TextField
            label={t('enrollment.guardian.fullName')}
            value={data.guardian.fullName}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                guardian: { ...prev.guardian, fullName: e.target.value },
              }))
            }
            required
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 6, md: 3 }}>
          <TextField
            label={t('enrollment.guardian.rg')}
            value={data.guardian.rg}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                guardian: { ...prev.guardian, rg: e.target.value },
              }))
            }
            required
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 6, md: 3 }}>
          <TextField
            label={t('enrollment.guardian.cpf')}
            value={data.guardian.cpf}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                guardian: { ...prev.guardian, cpf: e.target.value },
              }))
            }
            required
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 6 }}>
          <TextField
            label={t('enrollment.guardian.email')}
            type="email"
            value={data.guardian.email}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                guardian: { ...prev.guardian, email: e.target.value },
              }))
            }
            required
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 6 }}>
          <TextField
            label={t('enrollment.guardian.phoneWhatsapp')}
            value={data.guardian.phoneWhatsapp}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                guardian: { ...prev.guardian, phoneWhatsapp: e.target.value },
              }))
            }
            required
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12 }}>
          <TextField
            label={t('enrollment.guardian.password')}
            type="password"
            value={data.guardian.password}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                guardian: { ...prev.guardian, password: e.target.value },
              }))
            }
            helperText={t('enrollment.guardian.siblingHint')}
            required
            fullWidth
          />
        </Grid>
      </Grid>
    </Stack>
  );
}
