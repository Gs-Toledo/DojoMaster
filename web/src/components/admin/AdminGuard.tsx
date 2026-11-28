'use client';

import React, { useEffect } from 'react';
import { useRouter } from 'next/navigation';
import { Box, CircularProgress } from '@mui/material';
import { AppShell } from '@/components/AppShell';
import { useAuth } from '@/lib/auth/AuthContext';

export function AdminGuard({ children }: { children: React.ReactNode }) {
  const { user, isAuthenticated, isLoading, getRoleHomePath } = useAuth();
  const router = useRouter();

  const isAdmin = user?.role === 'Admin';

  useEffect(() => {
    if (isLoading) return;
    if (!isAuthenticated) {
      router.replace('/login');
      return;
    }
    if (!isAdmin) {
      router.replace(getRoleHomePath(user?.role));
    }
  }, [isAuthenticated, isLoading, isAdmin, router, getRoleHomePath, user?.role]);

  if (isLoading || !isAuthenticated || !isAdmin) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', minHeight: '60vh' }}>
        <CircularProgress />
      </Box>
    );
  }

  return <AppShell>{children}</AppShell>;
}
