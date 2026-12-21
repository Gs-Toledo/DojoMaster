'use client';

import React, { useEffect, useState } from 'react';
import Link from 'next/link';
import LockResetIcon from '@mui/icons-material/LockReset';
import Alert from '@mui/material/Alert';
import AlertTitle from '@mui/material/AlertTitle';
import Autocomplete from '@mui/material/Autocomplete';
import Avatar from '@mui/material/Avatar';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Card from '@mui/material/Card';
import CardContent from '@mui/material/CardContent';
import CircularProgress from '@mui/material/CircularProgress';
import Container from '@mui/material/Container';
import Stack from '@mui/material/Stack';
import TextField from '@mui/material/TextField';
import Typography from '@mui/material/Typography';
import { useMutation } from '@tanstack/react-query';
import { sanitizeEmailOrIdentifier } from '@dojomaster/shared/sanitizers';
import {
  isServerUnavailableError,
  usePublicAcademies,
} from '@/features/auth/hooks/usePublicAcademies';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type {
  AcademyBrandingDto,
  ForgotPasswordRequest,
  MessageResponse,
} from '@/lib/api/types';
import { useAuth } from '@/lib/auth/AuthContext';
import { useI18n } from '@/lib/i18n';
import { useTenantTheme } from '@/lib/theme/TenantThemeProvider';

export default function ForgotPasswordPage() {
  const { academySlug: savedSlug } = useAuth();
  const { setBranding } = useTenantTheme();
  const { t, translateApiError } = useI18n();

  const [selectedAcademy, setSelectedAcademy] = useState<AcademyBrandingDto | null>(null);
  const [identifier, setIdentifier] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  const academiesQuery = usePublicAcademies();

  const academies = academiesQuery.data ?? [];
  const isServerUnavailable =
    academiesQuery.isError && isServerUnavailableError(academiesQuery.error);

  useEffect(() => {
    if (selectedAcademy || academies.length === 0) {
      return;
    }

    const match = savedSlug
      ? academies.find((item) => item.slug === savedSlug)
      : academies.length === 1
        ? academies[0]
        : undefined;

    if (match) {
      setSelectedAcademy(match);
      setBranding(match);
    }
  }, [academies, savedSlug, selectedAcademy, setBranding]);

  const mutation = useMutation({
    mutationFn: (payload: ForgotPasswordRequest) =>
      apiClient.post<MessageResponse>('/api/auth/forgot-password', payload, {
        authenticated: false,
      }),
    onSuccess: (data) => {
      setErrorMessage(null);
      setSuccessMessage(data.message);
    },
    onError: (error) => {
      setSuccessMessage(null);
      if (error instanceof ApiClientError) {
        setErrorMessage(translateApiError(error.errorCode, error.apiMessage));
      } else {
        setErrorMessage(translateApiError('UNKNOWN_ERROR'));
      }
    },
  });

  const handleSubmit = (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);
    setSuccessMessage(null);

    const cleanedIdentifier = sanitizeEmailOrIdentifier(identifier);
    setIdentifier(cleanedIdentifier);

    if (!selectedAcademy?.slug || !cleanedIdentifier) {
      setErrorMessage(t('auth.requiredFields'));
      return;
    }

    mutation.mutate({
      academySlug: selectedAcademy.slug,
      identifier: cleanedIdentifier,
    });
  };

  return (
    <Box
      sx={{
        minHeight: '100vh',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        bgcolor: 'background.default',
        py: 4,
      }}
    >
      <Container maxWidth="xs">
        <Card elevation={2} sx={{ borderRadius: 3 }}>
          <CardContent sx={{ p: 4 }}>
            <Stack spacing={2} alignItems="center" mb={3}>
              <Avatar sx={{ bgcolor: 'primary.main', width: 56, height: 56 }}>
                <LockResetIcon fontSize="large" />
              </Avatar>
              <Box textAlign="center">
                <Typography variant="h5" fontWeight={700}>
                  {t('auth.forgotPasswordTitle')}
                </Typography>
                <Typography variant="body2" color="text.secondary" mt={0.5}>
                  {t('auth.forgotPasswordSubtitle')}
                </Typography>
              </Box>
            </Stack>

            {isServerUnavailable && (
              <Alert
                severity="warning"
                sx={{ mb: 2 }}
                action={
                  <Button
                    color="inherit"
                    size="small"
                    onClick={() => {
                      academiesQuery.refetch().catch(() => {});
                    }}
                  >
                    {t('auth.retryConnection')}
                  </Button>
                }
              >
                <AlertTitle>{t('auth.serverUnavailableTitle')}</AlertTitle>
                {t('auth.serverUnavailableDescription')}
              </Alert>
            )}

            {errorMessage && (
              <Alert severity="error" sx={{ mb: 2 }}>
                {errorMessage}
              </Alert>
            )}

            {successMessage && (
              <Alert severity="success" sx={{ mb: 2 }}>
                {successMessage}
              </Alert>
            )}

            <Box component="form" onSubmit={handleSubmit} noValidate>
              <Stack spacing={2}>
                <Autocomplete
                  options={academies}
                  value={selectedAcademy}
                  loading={academiesQuery.isLoading}
                  onChange={(_e, value) => {
                    setSelectedAcademy(value);
                    if (value) {
                      setBranding(value);
                    }
                  }}
                  getOptionLabel={(option) => option.name}
                  isOptionEqualToValue={(option, value) => option.slug === value.slug}
                  noOptionsText={t('auth.academyEmpty')}
                  renderInput={(params) => (
                    <TextField
                      {...params}
                      label={t('auth.academySlugLabel')}
                      placeholder={t('auth.academySlugPlaceholder')}
                      required
                    />
                  )}
                />

                <TextField
                  label={t('auth.identifierLabel')}
                  placeholder={t('auth.identifierPlaceholder')}
                  value={identifier}
                  onChange={(e) => setIdentifier(e.target.value)}
                  onBlur={() => setIdentifier((prev) => sanitizeEmailOrIdentifier(prev))}
                  required
                  fullWidth
                />

                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  fullWidth
                  disabled={mutation.isPending}
                  startIcon={
                    mutation.isPending ? <CircularProgress size={18} color="inherit" /> : undefined
                  }
                >
                  {t('auth.forgotPasswordSubmit')}
                </Button>

                <Box textAlign="center">
                  <Button component={Link} href="/login" variant="text" size="small">
                    {t('auth.backToLogin')}
                  </Button>
                </Box>
              </Stack>
            </Box>
          </CardContent>
        </Card>
      </Container>
    </Box>
  );
}
