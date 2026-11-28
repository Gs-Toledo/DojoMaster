'use client';

import React, { useState } from 'react';
import { useRouter } from 'next/navigation';
import SportsMartialArtsIcon from '@mui/icons-material/SportsMartialArts';
import VisibilityIcon from '@mui/icons-material/Visibility';
import VisibilityOffIcon from '@mui/icons-material/VisibilityOff';
import Alert from '@mui/material/Alert';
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
import { ApiClientError } from '@/lib/api/client';
import { useAuth } from '@/lib/auth/AuthContext';
import { useI18n } from '@/lib/i18n';
import { useTenantTheme } from '@/lib/theme/TenantThemeProvider';

export default function LoginPage() {
  const router = useRouter();
  const { login, academySlug: savedSlug, getRoleHomePath } = useAuth();
  const { branding, loadBrandingBySlug, isLoadingBranding } = useTenantTheme();
  const { t, translateApiError } = useI18n();

  const [academySlug, setAcademySlug] = useState(savedSlug ?? '');
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleSlugBlur = async () => {
    if (academySlug.trim().length >= 2) {
      await loadBrandingBySlug(academySlug);
    }
  };

  const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    if (!academySlug.trim() || !identifier.trim() || !password) {
      setErrorMessage(t('auth.requiredFields'));
      return;
    }

    setSubmitting(true);
    try {
      const user = await login(academySlug, identifier, password);
      router.replace(getRoleHomePath(user.role));
    } catch (error) {
      if (error instanceof ApiClientError) {
        setErrorMessage(translateApiError(error.errorCode, error.apiMessage));
      } else {
        setErrorMessage(translateApiError('UNKNOWN_ERROR'));
      }
    } finally {
      setSubmitting(false);
    }
  };

  const academyTitle = branding?.name || t('common.appName');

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
              {branding?.logoUrl ? (
                <Avatar
                  src={branding.logoUrl}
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
                  {branding?.addressDisplay || t('auth.subtitle')}
                </Typography>
              </Box>
            </Stack>

            {errorMessage && (
              <Alert severity="error" sx={{ mb: 2.5 }} role="alert">
                {errorMessage}
              </Alert>
            )}

            <Box component="form" onSubmit={handleSubmit} noValidate>
              <Stack spacing={2}>
                <TextField
                  label={t('auth.academySlugLabel')}
                  placeholder={t('auth.academySlugPlaceholder')}
                  value={academySlug}
                  onChange={(e) => setAcademySlug(e.target.value)}
                  onBlur={handleSlugBlur}
                  required
                  fullWidth
                  autoComplete="organization"
                  slotProps={{
                    input: {
                      endAdornment: isLoadingBranding ? (
                        <InputAdornment position="end">
                          <CircularProgress size={18} />
                        </InputAdornment>
                      ) : undefined,
                    },
                  }}
                />

                <TextField
                  label={t('auth.identifierLabel')}
                  placeholder={t('auth.identifierPlaceholder')}
                  value={identifier}
                  onChange={(e) => setIdentifier(e.target.value)}
                  required
                  fullWidth
                  autoComplete="username"
                />

                <TextField
                  label={t('auth.passwordLabel')}
                  type={showPassword ? 'text' : 'password'}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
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
                  sx={{ mt: 1, py: 1.25 }}
                >
                  {submitting ? t('auth.submitting') : t('auth.submit')}
                </Button>
              </Stack>
            </Box>
          </CardContent>
        </Card>
      </Container>
    </Box>
  );
}
