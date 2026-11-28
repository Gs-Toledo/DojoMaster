'use client';

import React from 'react';
import Checkbox from '@mui/material/Checkbox';
import Divider from '@mui/material/Divider';
import FormControlLabel from '@mui/material/FormControlLabel';
import Grid from '@mui/material/Grid';
import Paper from '@mui/material/Paper';
import Stack from '@mui/material/Stack';
import TextField from '@mui/material/TextField';
import Typography from '@mui/material/Typography';
import { SignatureCanvas } from '@/components/SignatureCanvas';
import { useI18n } from '@/lib/i18n';
import { type EnrollmentFormData, isMinorFromBirthDate } from './types';

export interface WaiverSignatureStepProps {
  data: EnrollmentFormData;
  onChange: (updater: (prev: EnrollmentFormData) => EnrollmentFormData) => void;
}

export function WaiverSignatureStep({ data, onChange }: WaiverSignatureStepProps) {
  const { t } = useI18n();
  const isMinor = isMinorFromBirthDate(data.birthDate);

  return (
    <Stack spacing={3}>
      <Typography variant="h6" component="h2">
        {t('enrollment.waiver.title')}
      </Typography>

      <Paper
        variant="outlined"
        sx={{
          p: 2.5,
          bgcolor: 'grey.50',
          maxHeight: 320,
          overflowY: 'auto',
        }}
      >
        <Stack spacing={1.25}>
          <Typography variant="subtitle1" fontWeight={700} align="center">
            {t('enrollment.waiver.lawTitle')}
          </Typography>
          <Typography variant="subtitle2" fontWeight={600} align="center">
            {t('enrollment.waiver.lawAuthority')}
          </Typography>
          <Typography variant="body2">{t('enrollment.waiver.lawPreamble')}</Typography>

          <Typography variant="body2" sx={{ lineHeight: 1.55 }}>
            <strong>{t('enrollment.waiver.lawArt1Label')}</strong> {t('enrollment.waiver.lawArt1Text')}
          </Typography>
          <Typography variant="body2" sx={{ lineHeight: 1.55 }}>
            <strong>{t('enrollment.waiver.lawArt1ParLabel')}</strong>{' '}
            {t('enrollment.waiver.lawArt1ParText')}
          </Typography>

          <Typography variant="body2" sx={{ lineHeight: 1.55 }}>
            <strong>{t('enrollment.waiver.lawArt2Label')}</strong> {t('enrollment.waiver.lawArt2Text')}
          </Typography>
          <Typography variant="body2" sx={{ lineHeight: 1.55 }}>
            <strong>{t('enrollment.waiver.lawArt2ParLabel')}</strong>{' '}
            {t('enrollment.waiver.lawArt2ParText')}
          </Typography>

          <Typography variant="body2" sx={{ lineHeight: 1.55 }}>
            <strong>{t('enrollment.waiver.lawArt3Label')}</strong> {t('enrollment.waiver.lawArt3Text')}
          </Typography>

          <Divider sx={{ my: 1 }} />

          <Typography variant="body2" fontWeight={500} sx={{ lineHeight: 1.55 }}>
            {t('enrollment.waiver.declaration')}
          </Typography>
        </Stack>
      </Paper>

      <TextField
        label={t('enrollment.waiver.locationLabel')}
        placeholder={t('enrollment.waiver.locationPlaceholder')}
        value={data.location}
        onChange={(e) => onChange((prev) => ({ ...prev, location: e.target.value }))}
        fullWidth
      />

      <Stack spacing={1}>
        <FormControlLabel
          control={
            <Checkbox
              checked={data.waiverAccepted}
              onChange={(e) =>
                onChange((prev) => ({ ...prev, waiverAccepted: e.target.checked }))
              }
              required
            />
          }
          label={t('enrollment.waiver.waiverCheckbox')}
        />

        <FormControlLabel
          control={
            <Checkbox
              checked={data.lgpdConsentAccepted}
              onChange={(e) =>
                onChange((prev) => ({ ...prev, lgpdConsentAccepted: e.target.checked }))
              }
              required
            />
          }
          label={t('enrollment.waiver.lgpdCheckbox')}
        />
      </Stack>

      <Divider />

      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: isMinor ? 6 : 12 }}>
          <SignatureCanvas
            label={t('enrollment.waiver.studentSignatureLabel')}
            value={data.waiverStudentSignatureBase64}
            onChange={(sig) =>
              onChange((prev) => ({ ...prev, waiverStudentSignatureBase64: sig }))
            }
            required
            dataTestId="student-signature-canvas"
          />
        </Grid>

        {isMinor && (
          <Grid size={{ xs: 12, md: 6 }}>
            <SignatureCanvas
              label={t('enrollment.waiver.guardianSignatureLabel')}
              value={data.waiverGuardianSignatureBase64}
              onChange={(sig) =>
                onChange((prev) => ({ ...prev, waiverGuardianSignatureBase64: sig }))
              }
              required
              dataTestId="guardian-signature-canvas"
            />
          </Grid>
        )}
      </Grid>
    </Stack>
  );
}
