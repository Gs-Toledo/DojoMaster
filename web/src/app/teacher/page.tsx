'use client';

import React, { useEffect } from 'react';
import { useRouter } from 'next/navigation';
import { Box, CircularProgress } from '@mui/material';
import { AppShell } from '@/components/AppShell';
import { TeacherPanel } from '@/components/teacher/TeacherPanel';
import { useAuth } from '@/lib/auth/AuthContext';

export default function TeacherPage() {
  const { user, isAuthenticated, isLoading, getRoleHomePath } = useAuth();
  const router = useRouter();

  const isAllowed = user?.role === 'Teacher' || user?.role === 'Admin';

  useEffect(() => {
    if (isLoading) return;
    if (!isAuthenticated) {
      router.replace('/login');
      return;
    }
    if (!isAllowed) {
      router.replace(getRoleHomePath(user?.role));
    }
  }, [isAuthenticated, isLoading, isAllowed, router, getRoleHomePath, user?.role]);

  if (isLoading || !isAuthenticated || !isAllowed) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', minHeight: '60vh' }}>
        <CircularProgress />
      </Box>
    );
  }

  return (
    <AppShell>
      <TeacherPanel />
    </AppShell>
  );
}
