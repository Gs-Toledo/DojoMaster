'use client';

import React, { useState } from 'react';
import { useRouter } from 'next/navigation';
import VpnKeyIcon from '@mui/icons-material/VpnKey';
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
import { useQueryClient } from '@tanstack/react-query';
import { sanitizePassword } from '@dojomaster/shared/sanitizers';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { AuthTokenResponse } from '@/lib/api/types';
import { useAuth } from '@/lib/auth/AuthContext';
import { useI18n } from '@/lib/i18n';

export default function FirstAccessPage() {
  const router = useRouter();
  const queryClient = useQueryClient();
  const { refreshCurrentUser, getRoleHomePath, logout } = useAuth();
  const { t, translateApiError } = useI18n();

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    const cleanedCurrent = sanitizePassword(currentPassword);
    const cleanedNew = sanitizePassword(newPassword);
    const cleanedConfirm = sanitizePassword(confirmPassword);

    if (!cleanedCurrent || !cleanedNew || !cleanedConfirm) {
      setErrorMessage(t('auth.requiredFields'));
      return;
    }

    if (cleanedNew !== cleanedConfirm) {
      setErrorMessage(t('auth.passwordMismatch'));
      return;
    }

    setSubmitting(true);
    try {
      const tokens = await apiClient.post<AuthTokenResponse>('/api/auth/change-initial-password', {
        currentPassword: cleanedCurrent,
        newPassword: cleanedNew,
      });

      await apiClient.getTokenStorage().setTokens(tokens);
      queryClient.clear();
      const updatedUser = await refreshCurrentUser();
      router.replace(getRoleHomePath(updatedUser?.role));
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
                <VpnKeyIcon fontSize="large" />
              </Avatar>
              <Box textAlign="center">
                <Typography variant="h5" fontWeight={700}>
                  {t('auth.firstAccessTitle')}
                </Typography>
                <Typography variant="body2" color="text.secondary" mt={0.5}>
                  {t('auth.firstAccessSubtitle')}
                </Typography>
              </Box>
            </Stack>

            {errorMessage && (
              <Alert severity="error" sx={{ mb: 2 }}>
                {errorMessage}
              </Alert>
            )}

            <Box component="form" onSubmit={handleSubmit} noValidate>
              <Stack spacing={2}>
                <TextField
                  label={t('auth.currentTempPasswordLabel')}
                  type="password"
                  value={currentPassword}
                  onChange={(e) => setCurrentPassword(e.target.value)}
                  required
                  fullWidth
                  autoComplete="current-password"
                />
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
                  disabled={submitting}
                  startIcon={submitting ? <CircularProgress size={18} color="inherit" /> : undefined}
                >
                  {t('auth.firstAccessSubmit')}
                </Button>
                <Button
                  variant="text"
                  size="small"
                  onClick={() => {
                    logout();
                    router.replace('/login');
                  }}
                >
                  {t('common.logout')}
                </Button>
              </Stack>
            </Box>
          </CardContent>
        </Card>
      </Container>
    </Box>
  );
}
