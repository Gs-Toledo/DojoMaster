'use client';

import React, { useEffect, useMemo, useState } from 'react';
import {
  Alert,
  Box,
  CircularProgress,
  Paper,
  Snackbar,
  Stack,
  Tab,
  Tabs,
  Typography,
} from '@mui/material';
import AccountBalanceWalletIcon from '@mui/icons-material/AccountBalanceWallet';
import BadgeIcon from '@mui/icons-material/Badge';
import PrivacyTipIcon from '@mui/icons-material/PrivacyTip';
import SchoolIcon from '@mui/icons-material/School';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient, ApiClientError } from '@/lib/api/client';
import type { MemberProfileDto } from '@/lib/api/types';
import { useAuth } from '@/lib/auth/AuthContext';
import { useI18n } from '@/lib/i18n';
import { queryKeys } from '@/lib/query/queryKeys';
import { FinancialTab } from './FinancialTab';
import { LgpdTab } from './LgpdTab';
import { ProfileHealthTab } from './ProfileHealthTab';
import { ProfileSwitcher } from './ProfileSwitcher';
import { TeachersTab } from './TeachersTab';

export interface MemberPortalProps {
  initialTab?: number;
}

export function MemberPortal({ initialTab = 0 }: MemberPortalProps) {
  const { t, translateApiError } = useI18n();
  const { user } = useAuth();
  const queryClient = useQueryClient();

  const [selectedProfileId, setSelectedProfileId] = useState<string>('');
  const [activeTab, setActiveTab] = useState<number>(initialTab);

  useEffect(() => {
    setActiveTab(initialTab);
  }, [initialTab]);
  const [snackbar, setSnackbar] = useState<{
    open: boolean;
    message: string;
    severity: 'success' | 'error' | 'info' | 'warning';
  }>({ open: false, message: '', severity: 'info' });

  const {
    data: profiles = [],
    isLoading,
    error,
  } = useQuery<MemberProfileDto[]>({
    queryKey: queryKeys.meProfiles,
    queryFn: () => apiClient.get<MemberProfileDto[]>('/api/me/profiles'),
  });

  useEffect(() => {
    if (profiles.length > 0 && !profiles.some((p) => p.id === selectedProfileId)) {
      setSelectedProfileId(profiles[0].id);
    }
  }, [profiles, selectedProfileId]);

  const selectedProfile = useMemo(
    () => profiles.find((p) => p.id === selectedProfileId) ?? profiles[0] ?? null,
    [profiles, selectedProfileId]
  );

  const handleNotify = (
    message: string,
    severity: 'success' | 'error' | 'info' | 'warning' = 'info'
  ) => {
    setSnackbar({ open: true, message, severity });
  };

  const handleProfileUpdated = async () => {
    await queryClient.invalidateQueries({ queryKey: queryKeys.meProfiles });
  };

  const errorMessage = error
    ? error instanceof ApiClientError
      ? translateApiError(error.errorCode, error.apiMessage)
      : t('errors.UNKNOWN_ERROR')
    : null;

  return (
    <Box sx={{ maxWidth: 1100, mx: 'auto' }}>
      <Stack spacing={0.5} sx={{ mb: 3 }}>
        <Typography variant="h4">{t('portal.title')}</Typography>
        <Typography variant="body2" color="text.secondary">
          {t('portal.subtitle')}
        </Typography>
      </Stack>

      {isLoading && (
        <Stack direction="row" spacing={1.5} alignItems="center" sx={{ py: 4 }}>
          <CircularProgress size={24} />
          <Typography variant="body2">{t('portal.loadingProfiles')}</Typography>
        </Stack>
      )}

      {!isLoading && errorMessage && (
        <Alert severity="error" sx={{ mb: 3 }}>
          {errorMessage}
        </Alert>
      )}

      {!isLoading && !errorMessage && profiles.length === 0 && (
        <Alert severity="info">{t('portal.noProfiles')}</Alert>
      )}

      {!isLoading && selectedProfile && (
        <>
          <ProfileSwitcher
            profiles={profiles}
            selectedProfileId={selectedProfile.id}
            currentUserId={user?.id}
            onSelectProfile={setSelectedProfileId}
          />

          <Paper variant="outlined">
            <Tabs
              value={activeTab}
              onChange={(_, next: number) => setActiveTab(next)}
              variant="scrollable"
              scrollButtons="auto"
              sx={{ borderBottom: 1, borderColor: 'divider' }}
            >
              <Tab
                icon={<AccountBalanceWalletIcon fontSize="small" />}
                iconPosition="start"
                label={t('portal.tabs.financial')}
              />
              <Tab
                icon={<BadgeIcon fontSize="small" />}
                iconPosition="start"
                label={t('portal.tabs.profileHealth')}
              />
              <Tab
                icon={<SchoolIcon fontSize="small" />}
                iconPosition="start"
                label={t('portal.tabs.teachers')}
              />
              <Tab
                icon={<PrivacyTipIcon fontSize="small" />}
                iconPosition="start"
                label={t('portal.tabs.lgpd')}
              />
            </Tabs>

            <Box sx={{ p: { xs: 2, sm: 3 } }}>
              {activeTab === 0 && (
                <FinancialTab profile={selectedProfile} onNotify={handleNotify} />
              )}
              {activeTab === 1 && (
                <ProfileHealthTab
                  profile={selectedProfile}
                  onNotify={handleNotify}
                  onProfileUpdated={handleProfileUpdated}
                />
              )}
              {activeTab === 2 && <TeachersTab profile={selectedProfile} />}
              {activeTab === 3 && (
                <LgpdTab
                  profile={selectedProfile}
                  onNotify={handleNotify}
                  onProfileUpdated={handleProfileUpdated}
                />
              )}
            </Box>
          </Paper>
        </>
      )}

      <Snackbar
        open={snackbar.open}
        autoHideDuration={4000}
        onClose={() => setSnackbar((prev) => ({ ...prev, open: false }))}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      >
        <Alert
          severity={snackbar.severity}
          variant="filled"
          onClose={() => setSnackbar((prev) => ({ ...prev, open: false }))}
        >
          {snackbar.message}
        </Alert>
      </Snackbar>
    </Box>
  );
}
