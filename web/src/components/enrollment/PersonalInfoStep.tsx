'use client';

import React from 'react';
import Checkbox from '@mui/material/Checkbox';
import Divider from '@mui/material/Divider';
import FormControl from '@mui/material/FormControl';
import FormControlLabel from '@mui/material/FormControlLabel';
import FormGroup from '@mui/material/FormGroup';
import FormLabel from '@mui/material/FormLabel';
import Grid from '@mui/material/Grid';
import InputLabel from '@mui/material/InputLabel';
import MenuItem from '@mui/material/MenuItem';
import Radio from '@mui/material/Radio';
import RadioGroup from '@mui/material/RadioGroup';
import Select from '@mui/material/Select';
import Stack from '@mui/material/Stack';
import TextField from '@mui/material/TextField';
import Typography from '@mui/material/Typography';
import type { ModalityDto } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import {
  type EnrollmentFormData,
  OFFICIAL_MODALITIES,
  PAYMENT_METHODS,
  PLAN_TYPES,
  isMinorFromBirthDate,
} from './types';

export interface PersonalInfoStepProps {
  data: EnrollmentFormData;
  modalities?: ModalityDto[];
  onChange: (updater: (prev: EnrollmentFormData) => EnrollmentFormData) => void;
}

export function PersonalInfoStep({ data, modalities = [], onChange }: PersonalInfoStepProps) {
  const { t } = useI18n();
  const isMinor = isMinorFromBirthDate(data.birthDate);
  const hasRealModalities = modalities.length > 0;

  const toggleModalityId = (modalityId: string) => {
    onChange((prev) => {
      const exists = prev.selectedModalityIds.includes(modalityId);
      const selectedModalityIds = exists
        ? prev.selectedModalityIds.filter((id) => id !== modalityId)
        : [...prev.selectedModalityIds, modalityId];
      return { ...prev, selectedModalityIds };
    });
  };

  const toggleModality = (modality: string) => {
    onChange((prev) => {
      const exists = prev.selectedModalities.includes(modality);
      const selectedModalities = exists
        ? prev.selectedModalities.filter((m) => m !== modality)
        : [...prev.selectedModalities, modality];
      return { ...prev, selectedModalities };
    });
  };

  return (
    <Stack spacing={3}>
      <Typography variant="h6" component="h2">
        {t('enrollment.personal.sectionTitle')}
      </Typography>

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, md: 6 }}>
          <TextField
            label={t('enrollment.personal.fullName')}
            value={data.fullName}
            onChange={(e) => onChange((prev) => ({ ...prev, fullName: e.target.value }))}
            required
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 6, md: 3 }}>
          <TextField
            label={t('enrollment.personal.cpf')}
            placeholder={t('enrollment.personal.cpfPlaceholder')}
            value={data.cpf}
            onChange={(e) => onChange((prev) => ({ ...prev, cpf: e.target.value }))}
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 6, md: 3 }}>
          <TextField
            label={t('enrollment.personal.birthDate')}
            type="date"
            value={data.birthDate}
            onChange={(e) => onChange((prev) => ({ ...prev, birthDate: e.target.value }))}
            required
            fullWidth
            slotProps={{ inputLabel: { shrink: true } }}
          />
        </Grid>

        <Grid size={{ xs: 12, md: 4 }}>
          <FormControl component="fieldset">
            <FormLabel component="legend">{t('enrollment.personal.sex')}</FormLabel>
            <RadioGroup
              row
              value={data.sex}
              onChange={(e) =>
                onChange((prev) => ({
                  ...prev,
                  sex: e.target.value as EnrollmentFormData['sex'],
                }))
              }
            >
              <FormControlLabel value="M" control={<Radio />} label={t('enrollment.personal.sexM')} />
              <FormControlLabel value="F" control={<Radio />} label={t('enrollment.personal.sexF')} />
            </RadioGroup>
          </FormControl>
        </Grid>

        <Grid size={{ xs: 12, sm: 6, md: 4 }}>
          <TextField
            label={t('enrollment.personal.email')}
            type="email"
            value={data.email}
            onChange={(e) => onChange((prev) => ({ ...prev, email: e.target.value }))}
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 6, md: 4 }}>
          <TextField
            label={t('enrollment.personal.phone')}
            placeholder={t('enrollment.personal.phonePlaceholder')}
            value={data.phone}
            onChange={(e) => onChange((prev) => ({ ...prev, phone: e.target.value }))}
            fullWidth
          />
        </Grid>

        {!isMinor && (
          <Grid size={{ xs: 12, sm: 6 }}>
            <TextField
              label={t('enrollment.personal.password')}
              type="password"
              value={data.password}
              onChange={(e) => onChange((prev) => ({ ...prev, password: e.target.value }))}
              helperText={t('enrollment.personal.passwordHelper')}
              fullWidth
            />
          </Grid>
        )}
      </Grid>

      <Divider />

      <Typography variant="subtitle1" fontWeight={600}>
        {t('enrollment.personal.addressSection')}
      </Typography>

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 8 }}>
          <TextField
            label={t('enrollment.personal.street')}
            value={data.address.street}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                address: { ...prev.address, street: e.target.value },
              }))
            }
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 4 }}>
          <TextField
            label={t('enrollment.personal.number')}
            value={data.address.number}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                address: { ...prev.address, number: e.target.value },
              }))
            }
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 4 }}>
          <TextField
            label={t('enrollment.personal.neighborhood')}
            value={data.address.neighborhood}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                address: { ...prev.address, neighborhood: e.target.value },
              }))
            }
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 12, sm: 4 }}>
          <TextField
            label={t('enrollment.personal.city')}
            value={data.address.city}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                address: { ...prev.address, city: e.target.value },
              }))
            }
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 6, sm: 2 }}>
          <TextField
            label={t('enrollment.personal.state')}
            value={data.address.state}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                address: { ...prev.address, state: e.target.value },
              }))
            }
            fullWidth
          />
        </Grid>

        <Grid size={{ xs: 6, sm: 2 }}>
          <TextField
            label={t('enrollment.personal.zip')}
            value={data.address.zip}
            onChange={(e) =>
              onChange((prev) => ({
                ...prev,
                address: { ...prev.address, zip: e.target.value },
              }))
            }
            fullWidth
          />
        </Grid>
      </Grid>

      <Divider />

      <Stack spacing={1}>
        <Typography variant="subtitle1" fontWeight={600}>
          {t('enrollment.personal.modalitiesSection')}
        </Typography>
        <Typography variant="body2" color="text.secondary">
          {t('enrollment.personal.modalitiesHint')}
        </Typography>

        <FormGroup>
          <Grid container spacing={0.5}>
            {hasRealModalities
              ? modalities.map((modality) => (
                  <Grid key={modality.id} size={{ xs: 6, sm: 4, md: 3 }}>
                    <FormControlLabel
                      control={
                        <Checkbox
                          checked={data.selectedModalityIds.includes(modality.id)}
                          onChange={() => toggleModalityId(modality.id)}
                        />
                      }
                      label={modality.name}
                    />
                  </Grid>
                ))
              : OFFICIAL_MODALITIES.map((modality) => (
                  <Grid key={modality} size={{ xs: 6, sm: 4, md: 3 }}>
                    <FormControlLabel
                      control={
                        <Checkbox
                          checked={data.selectedModalities.includes(modality)}
                          onChange={() => toggleModality(modality)}
                        />
                      }
                      label={modality}
                    />
                  </Grid>
                ))}
            <Grid size={{ xs: 6, sm: 4, md: 3 }}>
              <FormControlLabel
                control={
                  <Checkbox
                    checked={data.hasOtherModality}
                    onChange={(e) =>
                      onChange((prev) => ({
                        ...prev,
                        hasOtherModality: e.target.checked,
                        otherModalityName: e.target.checked ? prev.otherModalityName : '',
                      }))
                    }
                  />
                }
                label={t('enrollment.personal.otherModality')}
              />
            </Grid>
          </Grid>
        </FormGroup>

        {data.hasOtherModality && (
          <TextField
            label={t('enrollment.personal.otherModality')}
            placeholder={t('enrollment.personal.otherModalityPlaceholder')}
            value={data.otherModalityName}
            onChange={(e) =>
              onChange((prev) => ({ ...prev, otherModalityName: e.target.value }))
            }
            fullWidth
            sx={{ mt: 1 }}
          />
        )}
      </Stack>

      <Divider />

      <Typography variant="subtitle1" fontWeight={600}>
        {t('enrollment.personal.planSection')}
      </Typography>

      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 6 }}>
          <FormControl fullWidth>
            <InputLabel id="enrollment-plan-type-label">
              {t('enrollment.personal.planType')}
            </InputLabel>
            <Select
              labelId="enrollment-plan-type-label"
              label={t('enrollment.personal.planType')}
              value={data.planType}
              onChange={(e) =>
                onChange((prev) => ({
                  ...prev,
                  planType: e.target.value as EnrollmentFormData['planType'],
                }))
              }
            >
              {PLAN_TYPES.map((plan) => (
                <MenuItem key={plan} value={plan}>
                  {t(`enrollment.personal.plans.${plan}`)}
                </MenuItem>
              ))}
            </Select>
          </FormControl>
        </Grid>

        <Grid size={{ xs: 12, sm: 6 }}>
          <FormControl fullWidth>
            <InputLabel id="enrollment-payment-method-label">
              {t('enrollment.personal.paymentMethod')}
            </InputLabel>
            <Select
              labelId="enrollment-payment-method-label"
              label={t('enrollment.personal.paymentMethod')}
              value={data.paymentMethod}
              onChange={(e) =>
                onChange((prev) => ({
                  ...prev,
                  paymentMethod: e.target.value as EnrollmentFormData['paymentMethod'],
                }))
              }
            >
              {PAYMENT_METHODS.map((method) => (
                <MenuItem key={method} value={method}>
                  {t(`enrollment.personal.paymentMethods.${method}`)}
                </MenuItem>
              ))}
            </Select>
          </FormControl>
        </Grid>
      </Grid>
    </Stack>
  );
}
