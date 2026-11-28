'use client';

import React, { Suspense, useEffect } from 'react';
import { useRouter, useSearchParams } from 'next/navigation';
import { Box, CircularProgress } from '@mui/material';
import { AppShell } from '@/components/AppShell';
import { MemberPortal } from '@/components/portal/MemberPortal';
import { useAuth } from '@/lib/auth/AuthContext';

function resolveTabIndex(tabParam: string | null): number {
  switch (tabParam) {
    case 'financial':
      return 0;
    case 'health':
      return 1;
    case 'teachers':
      return 2;
    case 'lgpd':
      return 3;
    default:
      return 0;
  }
}

function PortalContent() {
  const searchParams = useSearchParams();
  const initialTab = resolveTabIndex(searchParams.get('tab'));
  return <MemberPortal initialTab={initialTab} />;
}

export default function PortalPage() {
  const { isAuthenticated, isLoading } = useAuth();
  const router = useRouter();

  useEffect(() => {
    if (!isLoading && !isAuthenticated) {
      router.replace('/login');
    }
  }, [isAuthenticated, isLoading, router]);

  if (isLoading || !isAuthenticated) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', minHeight: '60vh' }}>
        <CircularProgress />
      </Box>
    );
  }

  return (
    <AppShell>
      <Suspense fallback={<CircularProgress />}>
        <PortalContent />
      </Suspense>
    </AppShell>
  );
}
