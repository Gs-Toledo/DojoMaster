'use client';

import React, { useEffect, useState } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import SportsMartialArtsIcon from '@mui/icons-material/SportsMartialArts';
import VisibilityIcon from '@mui/icons-material/Visibility';
import VisibilityOffIcon from '@mui/icons-material/VisibilityOff';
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
import IconButton from '@mui/material/IconButton';
import InputAdornment from '@mui/material/InputAdornment';
import Stack from '@mui/material/Stack';
import TextField from '@mui/material/TextField';
import Typography from '@mui/material/Typography';
import { sanitizeEmailOrIdentifier, sanitizePassword } from '@dojomaster/shared/sanitizers';
import {
  isServerUnavailableError,
  usePublicAcademies,
} from '@/features/auth/hooks/usePublicAcademies';
import { ApiClientError } from '@/lib/api/client';
import type { AcademyBrandingDto } from '@/lib/api/types';
import { useAuth } from '@/lib/auth/AuthContext';
import { useI18n } from '@/lib/i18n';
import { useTenantTheme } from '@/lib/theme/TenantThemeProvider';

export default function LoginPage() {
  const router = useRouter();
  const { login, academySlug: savedSlug, getRoleHomePath } = useAuth();
  const { branding, setBranding } = useTenantTheme();
  const { t, translateApiError } = useI18n();

  const [selectedAcademy, setSelectedAcademy] = useState<AcademyBrandingDto | null>(null);
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [submitServerUnavailable, setSubmitServerUnavailable] = useState(false);

  const academiesQuery = usePublicAcademies();

  const academies = academiesQuery.data ?? [];
  const isServerUnavailable =
    submitServerUnavailable ||
    (academiesQuery.isError && isServerUnavailableError(academiesQuery.error));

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

  const handleAcademyChange = (_event: React.SyntheticEvent, value: AcademyBrandingDto | null) => {
    setSelectedAcademy(value);
    if (value) {
      setBranding(value);
    }
  };

  const handleIdentifierBlur = () => {
    setIdentifier((prev) => sanitizeEmailOrIdentifier(prev));
  };

  const handlePasswordBlur = () => {
    setPassword((prev) => sanitizePassword(prev));
  };

  const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);
    setSubmitServerUnavailable(false);

    const cleanedIdentifier = sanitizeEmailOrIdentifier(identifier);
    const cleanedPassword = sanitizePassword(password);
    setIdentifier(cleanedIdentifier);
    setPassword(cleanedPassword);

    if (!selectedAcademy?.slug || !cleanedIdentifier || !cleanedPassword) {
      setErrorMessage(t('auth.requiredFields'));
      return;
    }

    setSubmitting(true);
    try {
      const user = await login(selectedAcademy.slug, cleanedIdentifier, cleanedPassword);
      if (user.mustChangePassword) {
        router.replace('/primeiro-acesso');
      } else {
        router.replace(getRoleHomePath(user.role));
      }
    } catch (error) {
      if (isServerUnavailableError(error)) {
        setSubmitServerUnavailable(true);
      } else if (error instanceof ApiClientError) {
        setErrorMessage(translateApiError(error.errorCode, error.apiMessage));
      } else {
        setErrorMessage(translateApiError('UNKNOWN_ERROR'));
      }
    } finally {
      setSubmitting(false);
    }
  };

  const activeBranding = selectedAcademy ?? branding;
  const academyTitle = activeBranding?.name || t('common.appName');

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
        <Card elevation={3}>
          <CardContent sx={{ p: 4 }}>
            <Stack spacing={2.5} alignItems="center" sx={{ mb: 3 }}>
              {activeBranding?.logoUrl ? (
                <Avatar
                  src={activeBranding.logoUrl}
                  alt={academyTitle}
                  sx={{ width: 64, height: 64 }}
                />
              ) : (
                <Avatar sx={{ bgcolor: 'primary.main', width: 64, height: 64 }}>
                  <SportsMartialArtsIcon fontSize="large" />
                </Avatar>
              )}
              <Box textAlign="center">
                <Typography variant="h5" component="h1">
                  {academyTitle}
                </Typography>
                <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                  {activeBranding?.addressDisplay || t('auth.subtitle')}
                </Typography>
              </Box>
            </Stack>

            {isServerUnavailable && (
              <Alert
                severity="warning"
                sx={{ mb: 2.5 }}
                role="alert"
                action={
                  <Button
                    color="inherit"
                    size="small"
                    disabled={academiesQuery.isFetching}
                    onClick={() => {
                      setSubmitServerUnavailable(false);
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
              <Alert severity="error" sx={{ mb: 2.5 }} role="alert">
                {errorMessage}
              </Alert>
            )}

            <Box component="form" onSubmit={handleSubmit} noValidate>
              <Stack spacing={2}>
                <Autocomplete
                  options={academies}
                  value={selectedAcademy}
                  onChange={handleAcademyChange}
                  loading={academiesQuery.isLoading}
                  noOptionsText={t('auth.academyEmpty')}
                  getOptionLabel={(option) => option.name}
                  isOptionEqualToValue={(option, value) => option.id === value.id}
                  renderOption={(props, option) => {
                    const { key, ...rest } = props;
                    return (
                      <Box component="li" key={key} {...rest} sx={{ display: 'flex', gap: 1.5, alignItems: 'center' }}>
                        <Box
                          sx={{
                            width: 14,
                            height: 14,
                            borderRadius: '50%',
                            bgcolor: option.primaryColor || 'primary.main',
                            flexShrink: 0,
                          }}
                        />
                        <Box>
                          <Typography variant="body2" fontWeight={600}>
                            {option.name}
                          </Typography>
                          {option.addressDisplay && (
                            <Typography variant="caption" color="text.secondary">
                              {option.addressDisplay}
                            </Typography>
                          )}
                        </Box>
                      </Box>
                    );
                  }}
                  renderInput={(params) => (
                    <TextField
                      {...params}
                      label={t('auth.academySlugLabel')}
                      placeholder={t('auth.academySlugPlaceholder')}
                      required
                      slotProps={{
                        input: {
                          ...params.InputProps,
                          endAdornment: (
                            <>
                              {academiesQuery.isLoading ? (
                                <CircularProgress color="inherit" size={18} />
                              ) : null}
                              {params.InputProps.endAdornment}
                            </>
                          ),
                        },
                      }}
                    />
                  )}
                />

                <TextField
                  label={t('auth.identifierLabel')}
                  placeholder={t('auth.identifierPlaceholder')}
                  value={identifier}
                  onChange={(e) => setIdentifier(e.target.value)}
                  onBlur={handleIdentifierBlur}
                  required
                  fullWidth
                  autoComplete="username"
                />

                <TextField
                  label={t('auth.passwordLabel')}
                  type={showPassword ? 'text' : 'password'}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  onBlur={handlePasswordBlur}
                  required
                  fullWidth
                  autoComplete="current-password"
                  slotProps={{
                    input: {
                      endAdornment: (
                        <InputAdornment position="end">
                          <IconButton
                            onClick={() => setShowPassword((prev) => !prev)}
                            edge="end"
                            aria-label={t('auth.passwordLabel')}
                          >
                            {showPassword ? <VisibilityOffIcon /> : <VisibilityIcon />}
                          </IconButton>
                        </InputAdornment>
                      ),
                    },
                  }}
                />

                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  fullWidth
                  disabled={submitting}
                  startIcon={submitting ? <CircularProgress size={18} color="inherit" /> : undefined}
                  sx={{ mt: 1, py: 1.25 }}
                >
                  {submitting ? t('auth.submitting') : t('auth.submit')}
                </Button>

                <Box textAlign="center">
                  <Button component={Link} href="/esqueci-senha" variant="text" size="small">
                    {t('auth.forgotPasswordLink')}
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
