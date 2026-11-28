'use client';

import React, { useEffect } from 'react';
import { useRouter } from 'next/navigation';
import Box from '@mui/material/Box';
import CircularProgress from '@mui/material/CircularProgress';
import Typography from '@mui/material/Typography';
import { useAuth } from '@/lib/auth/AuthContext';
import { useI18n } from '@/lib/i18n';

export default function HomePage() {
  const router = useRouter();
  const { user, isLoading, getRoleHomePath } = useAuth();
  const { t } = useI18n();

  useEffect(() => {
    if (isLoading) {
      return;
    }
    if (user) {
      router.replace(getRoleHomePath(user.role));
    } else {
      router.replace('/login');
    }
  }, [isLoading, user, router, getRoleHomePath]);

  return (
    <Box
      sx={{
        minHeight: '100vh',
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'center',
        justifyContent: 'center',
        gap: 2,
      }}
    >
      <CircularProgress />
      <Typography variant="body2" color="text.secondary">
        {t('common.loading')}
      </Typography>
    </Box>
  );
}
