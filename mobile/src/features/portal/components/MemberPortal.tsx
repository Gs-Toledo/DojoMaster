import React, { useEffect, useMemo, useState } from 'react';
import { RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { Button, Chip, Snackbar, Text, useTheme } from 'react-native-paper';
import { ApiClientError } from '@dojomaster/shared/client';
import { translate, translateApiError } from '@dojomaster/shared/i18n';
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/StateViews';
import { useMemberProfilesQuery } from '@/features/portal/hooks/useMemberPortal';
import { useAuth } from '@/providers/AuthContext';
import { useTenantTheme } from '@/providers/TenantThemeProvider';
import { FinancialTab } from './FinancialTab';
import { HealthTab } from './HealthTab';
import { TeachersTab } from './TeachersTab';

export type PortalTabKey = 'financial' | 'health' | 'teachers';

export interface MemberPortalProps {
  initialTab?: PortalTabKey;
}

export function MemberPortal({ initialTab = 'financial' }: Readonly<MemberPortalProps>) {
  const theme = useTheme();
  const { user, logout } = useAuth();
  const { branding } = useTenantTheme();
  const { data: profiles = [], isLoading, isRefetching, error, refetch } =
    useMemberProfilesQuery();

  const [selectedProfileId, setSelectedProfileId] = useState<string>('');
  const [activeTab, setActiveTab] = useState<PortalTabKey>(initialTab);
  const [snackbarMessage, setSnackbarMessage] = useState<string | null>(null);

  useEffect(() => {
    if (profiles.length > 0 && !profiles.some((p) => p.id === selectedProfileId)) {
      setSelectedProfileId(profiles[0].id);
    }
  }, [profiles, selectedProfileId]);

  const selectedProfile = useMemo(
    () => profiles.find((p) => p.id === selectedProfileId) ?? profiles[0] ?? null,
    [profiles, selectedProfileId]
  );

  const errorMessage = useMemo(() => {
    if (!error) {
      return null;
    }
    if (error instanceof ApiClientError) {
      return translateApiError(error.errorCode, error.apiMessage);
    }
    return translate('errors.UNKNOWN_ERROR');
  }, [error]);

  const handleNotify = (message: string) => {
    setSnackbarMessage(message);
  };

  if (isLoading) {
    return <LoadingState message={translate('portal.loadingProfiles')} />;
  }

  if (errorMessage) {
    return <ErrorState message={errorMessage} onRetry={() => void refetch()} />;
  }

  if (!selectedProfile) {
    return <EmptyState title={translate('portal.noProfiles')} />;
  }

  return (
    <View style={[styles.root, { backgroundColor: theme.colors.background }]}>
      <ScrollView
        contentContainerStyle={styles.scrollContent}
        refreshControl={
          <RefreshControl
            refreshing={isRefetching}
            onRefresh={() => void refetch()}
            colors={[theme.colors.primary]}
          />
        }
      >
        <View style={styles.header}>
          <View style={styles.headerText}>
            <Text variant="labelMedium" style={{ color: theme.colors.primary }}>
              {branding?.name ?? translate('common.appName')}
            </Text>
            <Text variant="headlineSmall" style={styles.title}>
              {translate('portal.title')}
            </Text>
          </View>
          <Button mode="text" compact onPress={() => void logout()} testID="button-logout">
            {translate('common.logout')}
          </Button>
        </View>

        <View style={styles.switcherSection}>
          <Text variant="labelMedium" style={{ color: theme.colors.onSurfaceVariant }}>
            {translate('portal.profileSwitcher')}
          </Text>
          <ScrollView
            horizontal
            showsHorizontalScrollIndicator={false}
            contentContainerStyle={styles.switcherRow}
          >
            {profiles.map((profile) => {
              const isSelected = profile.id === selectedProfile.id;
              const isSelf = Boolean(user?.id && profile.userId === user.id);
              const relationLabel = isSelf
                ? translate('portal.badgeSelf')
                : translate('portal.badgeDependent');

              return (
                <Chip
                  key={profile.id}
                  selected={isSelected}
                  mode={isSelected ? 'flat' : 'outlined'}
                  onPress={() => setSelectedProfileId(profile.id)}
                  testID={`profile-chip-${profile.id}`}
                >
                  {`${profile.fullName} (${relationLabel})`}
                </Chip>
              );
            })}
          </ScrollView>
        </View>

        <ScrollView
          horizontal
          showsHorizontalScrollIndicator={false}
          contentContainerStyle={styles.tabsRow}
        >
          <Button
            mode={activeTab === 'financial' ? 'contained' : 'outlined'}
            compact
            onPress={() => setActiveTab('financial')}
            testID="tab-financial"
          >
            {translate('portal.tabs.financial')}
          </Button>
          <Button
            mode={activeTab === 'health' ? 'contained' : 'outlined'}
            compact
            onPress={() => setActiveTab('health')}
            testID="tab-health"
          >
            {translate('portal.tabs.profileHealth')}
          </Button>
          <Button
            mode={activeTab === 'teachers' ? 'contained' : 'outlined'}
            compact
            onPress={() => setActiveTab('teachers')}
            testID="tab-teachers"
          >
            {translate('portal.tabs.teachers')}
          </Button>
        </ScrollView>

        {activeTab === 'financial' ? (
          <FinancialTab profile={selectedProfile} onNotify={handleNotify} />
        ) : null}
        {activeTab === 'health' ? (
          <HealthTab profile={selectedProfile} onNotify={handleNotify} />
        ) : null}
        {activeTab === 'teachers' ? <TeachersTab profile={selectedProfile} /> : null}
      </ScrollView>

      <Snackbar
        visible={Boolean(snackbarMessage)}
        onDismiss={() => setSnackbarMessage(null)}
        duration={3500}
        testID="portal-snackbar"
      >
        {snackbarMessage ?? ''}
      </Snackbar>
    </View>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
  },
  scrollContent: {
    padding: 16,
    gap: 16,
    paddingBottom: 48,
  },
  header: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    gap: 8,
  },
  headerText: {
    flex: 1,
    gap: 2,
  },
  title: {
    fontWeight: '700',
  },
  switcherSection: {
    gap: 8,
  },
  switcherRow: {
    gap: 8,
    paddingVertical: 2,
  },
  tabsRow: {
    gap: 8,
    paddingVertical: 2,
  },
});
