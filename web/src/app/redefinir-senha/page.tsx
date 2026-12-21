'use client';

import React, { Suspense, useState } from 'react';
import Link from 'next/link';
import { useSearchParams } from 'next/navigation';
import LockResetIcon from '@mui/icons-material/LockReset';
import Alert from '@mui/material/Alert';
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
import { sanitizePassword } from '@dojomaster/shared/sanitizers';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { MessageResponse, ResetPasswordRequest } from '@/lib/api/types';
import { useI18n } from '@/lib/i18n';

function ResetPasswordForm() {
  const searchParams = useSearchParams();
  const token = searchParams.get('token')?.trim() ?? '';
  const { t, translateApiError } = useI18n();

  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: (payload: ResetPasswordRequest) =>
      apiClient.post<MessageResponse>('/api/auth/reset-password', payload, {
        authenticated: false,
      }),
    onSuccess: (data) => {
      setErrorMessage(null);
      setSuccessMessage(data.message);
      setNewPassword('');
      setConfirmPassword('');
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

    if (!token) {
      setErrorMessage(t('auth.invalidResetLink'));
      return;
    }

    const cleanedNew = sanitizePassword(newPassword);
    const cleanedConfirm = sanitizePassword(confirmPassword);
    if (!cleanedNew || !cleanedConfirm) {
      setErrorMessage(t('auth.requiredFields'));
      return;
    }

    if (cleanedNew !== cleanedConfirm) {
      setErrorMessage(t('auth.passwordMismatch'));
      return;
    }

    mutation.mutate({ token, newPassword: cleanedNew });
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
                  {t('auth.resetPasswordTitle')}
                </Typography>
                <Typography variant="body2" color="text.secondary" mt={0.5}>
                  {t('auth.resetPasswordSubtitle')}
                </Typography>
              </Box>
            </Stack>

            {!token && (
              <Alert severity="warning" sx={{ mb: 2 }}>
                {t('auth.invalidResetLink')}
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
                <TextField
                  label={t('auth.newPasswordLabel')}
                  type="password"
                  value={newPassword}
                  onChange={(e) => setNewPassword(e.target.value)}
                  required
                  fullWidth
                  autoComplete="new-password"
                />

                <TextField
                  label={t('auth.confirmPasswordLabel')}
                  type="password"
                  value={confirmPassword}
                  onChange={(e) => setConfirmPassword(e.target.value)}
                  required
                  fullWidth
                  autoComplete="new-password"
                />

                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  fullWidth
                  disabled={mutation.isPending || !token}
                  startIcon={
                    mutation.isPending ? <CircularProgress size={18} color="inherit" /> : undefined
                  }
                >
                  {t('auth.resetPasswordSubmit')}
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

export default function ResetPasswordPage() {
  return (
    <Suspense
      fallback={
        <Box
          sx={{
            minHeight: '100vh',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
          }}
        >
          <CircularProgress />
        </Box>
      }
    >
      <ResetPasswordForm />
    </Suspense>
  );
}
