'use client';

import React, { useEffect, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Grid,
  Paper,
  Snackbar,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import SaveIcon from '@mui/icons-material/Save';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { AcademyBrandingDto, UpdateBrandingRequest } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import {
  DEFAULT_PRIMARY_COLOR,
  DEFAULT_SECONDARY_COLOR,
  useTenantTheme,
} from '@/lib/theme/TenantThemeProvider';

export function AdminBranding() {
  const { t, translateApiError } = useI18n();
  const { branding, setBranding } = useTenantTheme();

  const [name, setName] = useState(branding?.name ?? '');
  const [addressDisplay, setAddressDisplay] = useState(branding?.addressDisplay ?? '');
  const [logoUrl, setLogoUrl] = useState(branding?.logoUrl ?? '');
  const [iconUrl, setIconUrl] = useState(branding?.iconUrl ?? '');
  const [watermarkUrl, setWatermarkUrl] = useState(branding?.watermarkUrl ?? '');
  const [bannerUrl, setBannerUrl] = useState(branding?.bannerUrl ?? '');
  const [primaryColor, setPrimaryColor] = useState(
    branding?.primaryColor ?? DEFAULT_PRIMARY_COLOR
  );
  const [secondaryColor, setSecondaryColor] = useState(
    branding?.secondaryColor ?? DEFAULT_SECONDARY_COLOR
  );
  const [isSaving, setIsSaving] = useState(false);
  const [snackbar, setSnackbar] = useState<{
    open: boolean;
    message: string;
    severity: 'success' | 'error';
  }>({ open: false, message: '', severity: 'success' });

  useEffect(() => {
    if (!branding) return;
    setName(branding.name ?? '');
    setAddressDisplay(branding.addressDisplay ?? '');
    setLogoUrl(branding.logoUrl ?? '');
    setIconUrl(branding.iconUrl ?? '');
    setWatermarkUrl(branding.watermarkUrl ?? '');
    setBannerUrl(branding.bannerUrl ?? '');
    setPrimaryColor(branding.primaryColor ?? DEFAULT_PRIMARY_COLOR);
    setSecondaryColor(branding.secondaryColor ?? DEFAULT_SECONDARY_COLOR);
  }, [branding]);

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    setIsSaving(true);
    try {
      const payload: UpdateBrandingRequest = {
        name: name.trim() || null,
        addressDisplay: addressDisplay.trim() || null,
        logoUrl: logoUrl.trim() || null,
        iconUrl: iconUrl.trim() || null,
        watermarkUrl: watermarkUrl.trim() || null,
        bannerUrl: bannerUrl.trim() || null,
        primaryColor: primaryColor.trim() || null,
        secondaryColor: secondaryColor.trim() || null,
      };
      const updated = await apiClient.put<AcademyBrandingDto>(
        '/api/academies/me/branding',
        payload
      );
      setBranding(updated);
      setSnackbar({ open: true, message: t('admin.branding.saved'), severity: 'success' });
    } catch (err) {
      const msg =
        err instanceof ApiClientError
          ? translateApiError(err.errorCode, err.apiMessage)
          : t('errors.UNKNOWN_ERROR');
      setSnackbar({ open: true, message: msg, severity: 'error' });
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Box sx={{ maxWidth: 900, mx: 'auto' }}>
      <Stack spacing={0.5} sx={{ mb: 3 }}>
        <Typography variant="h4">{t('admin.brandingTitle')}</Typography>
        <Typography variant="body2" color="text.secondary">
          {t('admin.branding.subtitle')}
        </Typography>
      </Stack>

      <Paper variant="outlined" sx={{ p: 3 }}>
        <form onSubmit={handleSubmit}>
          <Grid container spacing={2.5}>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.name')}
                value={name}
                onChange={(e) => setName(e.target.value)}
                fullWidth
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.addressDisplay')}
                value={addressDisplay}
                onChange={(e) => setAddressDisplay(e.target.value)}
                fullWidth
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.primaryColor')}
                value={primaryColor}
                onChange={(e) => setPrimaryColor(e.target.value)}
                fullWidth
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.secondaryColor')}
                value={secondaryColor}
                onChange={(e) => setSecondaryColor(e.target.value)}
                fullWidth
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.logoUrl')}
                value={logoUrl}
                onChange={(e) => setLogoUrl(e.target.value)}
                fullWidth
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.iconUrl')}
                value={iconUrl}
                onChange={(e) => setIconUrl(e.target.value)}
                fullWidth
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.watermarkUrl')}
                value={watermarkUrl}
                onChange={(e) => setWatermarkUrl(e.target.value)}
                fullWidth
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.bannerUrl')}
                value={bannerUrl}
                onChange={(e) => setBannerUrl(e.target.value)}
                fullWidth
              />
            </Grid>
            <Grid size={{ xs: 12 }}>
              <Button
                type="submit"
                variant="contained"
                startIcon={<SaveIcon />}
                disabled={isSaving}
              >
                {isSaving ? t('admin.branding.saving') : t('admin.branding.saveButton')}
              </Button>
            </Grid>
          </Grid>
        </form>
      </Paper>

      <Snackbar
        open={snackbar.open}
        autoHideDuration={4000}
        onClose={() => setSnackbar((prev) => ({ ...prev, open: false }))}
      >
        <Alert severity={snackbar.severity} variant="filled">
          {snackbar.message}
        </Alert>
      </Snackbar>
    </Box>
  );
}
