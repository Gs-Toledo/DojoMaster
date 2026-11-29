'use client';

import React, { useEffect, useState } from 'react';
import SaveIcon from '@mui/icons-material/Save';
import {
  Alert,
  Box,
  Button,
  CircularProgress,
  Grid,
  InputAdornment,
  Paper,
  Snackbar,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { AcademyBrandingDto, UpdateBrandingRequest } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';
import {
  DEFAULT_PRIMARY_COLOR,
  DEFAULT_SECONDARY_COLOR,
  useTenantTheme,
} from '@/lib/theme/TenantThemeProvider';

const HEX6_REGEX = /^#[0-9a-fA-F]{6}$/;

function toPickerHex(color: string, fallback: string): string {
  const trimmed = color.trim();
  return HEX6_REGEX.test(trimmed) ? trimmed : fallback;
}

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
  const [confirmOpen, setConfirmOpen] = useState(false);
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

  const handleRequestSubmit = (event: React.FormEvent) => {
    event.preventDefault();
    setConfirmOpen(true);
  };

  const handleConfirmSave = async () => {
    setConfirmOpen(false);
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

  const pickerPrimary = toPickerHex(primaryColor, DEFAULT_PRIMARY_COLOR);
  const pickerSecondary = toPickerHex(secondaryColor, DEFAULT_SECONDARY_COLOR);

  return (
    <Box sx={{ maxWidth: 900, mx: 'auto' }}>
      <Stack spacing={0.5} sx={{ mb: 3 }}>
        <Typography variant="h4">{t('admin.brandingTitle')}</Typography>
        <Typography variant="body2" color="text.secondary">
          {t('admin.branding.subtitle')}
        </Typography>
      </Stack>

      <Paper variant="outlined" sx={{ p: 3 }}>
        <form onSubmit={handleRequestSubmit}>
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
                slotProps={{
                  input: {
                    startAdornment: (
                      <InputAdornment position="start">
                        <Box
                          component="input"
                          type="color"
                          aria-label="Paleta primária"
                          value={pickerPrimary}
                          onChange={(e: React.ChangeEvent<HTMLInputElement>) =>
                            setPrimaryColor(e.target.value.toUpperCase())
                          }
                          sx={{
                            width: 32,
                            height: 32,
                            p: 0,
                            border: 'none',
                            borderRadius: 1,
                            bgcolor: 'transparent',
                            cursor: 'pointer',
                          }}
                        />
                      </InputAdornment>
                    ),
                  },
                }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label={t('admin.branding.secondaryColor')}
                value={secondaryColor}
                onChange={(e) => setSecondaryColor(e.target.value)}
                fullWidth
                slotProps={{
                  input: {
                    startAdornment: (
                      <InputAdornment position="start">
                        <Box
                          component="input"
                          type="color"
                          aria-label="Paleta secundária"
                          value={pickerSecondary}
                          onChange={(e: React.ChangeEvent<HTMLInputElement>) =>
                            setSecondaryColor(e.target.value.toUpperCase())
                          }
                          sx={{
                            width: 32,
                            height: 32,
                            p: 0,
                            border: 'none',
                            borderRadius: 1,
                            bgcolor: 'transparent',
                            cursor: 'pointer',
                          }}
                        />
                      </InputAdornment>
                    ),
                  },
                }}
              />
            </Grid>
            <Grid size={{ xs: 12 }}>
              <Paper
                variant="outlined"
                sx={{
                  p: 2,
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  flexWrap: 'wrap',
                  gap: 2,
                  borderLeft: 6,
                  borderLeftColor: pickerPrimary,
                }}
              >
                <Box>
                  <Typography variant="subtitle2" fontWeight={700}>
                    Prévia da identidade visual
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    {name.trim() || 'Sua Academia'} — Primária {pickerPrimary} / Secundária{' '}
                    {pickerSecondary}
                  </Typography>
                </Box>
                <Stack direction="row" spacing={1}>
                  <Box
                    sx={{
                      px: 2,
                      py: 0.75,
                      borderRadius: 1.5,
                      bgcolor: pickerPrimary,
                      color: '#FFFFFF',
                      fontSize: 13,
                      fontWeight: 600,
                    }}
                  >
                    Primária
                  </Box>
                  <Box
                    sx={{
                      px: 2,
                      py: 0.75,
                      borderRadius: 1.5,
                      bgcolor: pickerSecondary,
                      color: '#FFFFFF',
                      fontSize: 13,
                      fontWeight: 600,
                    }}
                  >
                    Secundária
                  </Box>
                </Stack>
              </Paper>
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
                startIcon={
                  isSaving ? <CircularProgress size={18} color="inherit" /> : <SaveIcon />
                }
                disabled={isSaving}
              >
                {isSaving ? t('admin.branding.saving') : t('admin.branding.saveButton')}
              </Button>
            </Grid>
          </Grid>
        </form>
      </Paper>

      <ConfirmDialog
        open={confirmOpen}
        title="Salvar identidade visual?"
        description="As cores, nome e imagens serão atualizados para todos os usuários da academia e no PDF oficial."
        confirmLabel="Confirmar"
        isLoading={isSaving}
        onCancel={() => setConfirmOpen(false)}
        onConfirm={handleConfirmSave}
      />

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
