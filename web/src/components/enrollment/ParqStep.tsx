'use client';

import React from 'react';
import MedicalInformationIcon from '@mui/icons-material/MedicalInformation';
import Alert from '@mui/material/Alert';
import AlertTitle from '@mui/material/AlertTitle';
import FormControl from '@mui/material/FormControl';
import FormControlLabel from '@mui/material/FormControlLabel';
import FormLabel from '@mui/material/FormLabel';
import Paper from '@mui/material/Paper';
import Radio from '@mui/material/Radio';
import RadioGroup from '@mui/material/RadioGroup';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';
import { useI18n } from '@/lib/i18n';
import {
  type EnrollmentFormData,
  type ParqFormFields,
  hasAnyPositiveParqAnswer,
} from './types';

const PARQ_QUESTION_KEYS: (keyof ParqFormFields)[] = [
  'q1HeartBp',
  'q2ChestPain',
  'q3Dizziness',
  'q4BoneJoint',
  'q5ContinuousMedication',
  'q6HeartBpTreatment',
  'q7SurgeryOrTreatment',
  'q8OtherReason',
];

export interface ParqStepProps {
  data: EnrollmentFormData;
  onChange: (updater: (prev: EnrollmentFormData) => EnrollmentFormData) => void;
}

export function ParqStep({ data, onChange }: ParqStepProps) {
  const { t } = useI18n();
  const hasPositive = hasAnyPositiveParqAnswer(data.parq);

  const handleAnswerChange = (key: keyof ParqFormFields, value: string) => {
    const isYes = value === 'yes';
    onChange((prev) => ({
      ...prev,
      parq: {
        ...prev.parq,
        [key]: isYes,
      },
    }));
  };

  return (
    <Stack spacing={2.5}>
      <Stack spacing={0.75}>
        <Typography variant="h6" component="h2">
          {t('enrollment.parq.title')}
        </Typography>
        <Typography variant="body2" color="text.secondary">
          {t('enrollment.parq.subtitle')}
        </Typography>
      </Stack>

      {hasPositive && (
        <Alert
          severity="warning"
          icon={<MedicalInformationIcon />}
          role="alert"
          data-testid="parq-medical-certificate-alert"
        >
          <AlertTitle>{t('enrollment.parq.medicalAlertTitle')}</AlertTitle>
          {t('enrollment.parq.medicalAlertBody')}
        </Alert>
      )}

      <Stack spacing={1.5}>
        {PARQ_QUESTION_KEYS.map((key) => {
          const questionText = t(`enrollment.parq.questions.${key}`);
          const currentValue = data.parq[key] ? 'yes' : 'no';

          return (
            <Paper key={key} variant="outlined" sx={{ p: 2 }}>
              <FormControl component="fieldset" fullWidth>
                <FormLabel
                  component="legend"
                  id={`parq-label-${key}`}
                  sx={{ color: 'text.primary', fontWeight: 500, mb: 1 }}
                >
                  {questionText}
                </FormLabel>
                <RadioGroup
                  row
                  aria-labelledby={`parq-label-${key}`}
                  name={`parq-${key}`}
                  value={currentValue}
                  onChange={(e) => handleAnswerChange(key, e.target.value)}
                >
                  <FormControlLabel
                    value="yes"
                    control={<Radio color="warning" />}
                    label={t('enrollment.parq.yes')}
                  />
                  <FormControlLabel
                    value="no"
                    control={<Radio />}
                    label={t('enrollment.parq.no')}
                  />
                </RadioGroup>
              </FormControl>
            </Paper>
          );
        })}
      </Stack>
    </Stack>
  );
}
