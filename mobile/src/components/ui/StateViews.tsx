import React from 'react';
import { StyleSheet, View } from 'react-native';
import { ActivityIndicator, Button, Text, useTheme } from 'react-native-paper';
import { translate } from '@dojomaster/shared/i18n';

export interface LoadingStateProps {
  message?: string;
  testID?: string;
}

export function LoadingState({ message, testID }: Readonly<LoadingStateProps>) {
  const theme = useTheme();
  const displayMessage = message ?? translate('common.loading');

  return (
    <View style={styles.container} testID={testID ?? 'loading-state'}>
      <ActivityIndicator size="large" color={theme.colors.primary} />
      <Text variant="bodyMedium" style={[styles.message, { color: theme.colors.onSurfaceVariant }]}>
        {displayMessage}
      </Text>
    </View>
  );
}

export interface ErrorStateProps {
  message: string;
  onRetry?: () => void;
  retryLabel?: string;
  testID?: string;
}

export function ErrorState({
  message,
  onRetry,
  retryLabel,
  testID,
}: Readonly<ErrorStateProps>) {
  const theme = useTheme();

  return (
    <View style={styles.container} testID={testID ?? 'error-state'}>
      <Text variant="bodyLarge" style={[styles.errorText, { color: theme.colors.error }]}>
        {message}
      </Text>
      {onRetry ? (
        <Button mode="contained" onPress={onRetry} style={styles.actionButton}>
          {retryLabel ?? translate('common.retry')}
        </Button>
      ) : null}
    </View>
  );
}

export interface EmptyStateProps {
  title: string;
  description?: string;
  actionLabel?: string;
  onAction?: () => void;
  testID?: string;
}

export function EmptyState({
  title,
  description,
  actionLabel,
  onAction,
  testID,
}: Readonly<EmptyStateProps>) {
  const theme = useTheme();

  return (
    <View style={styles.container} testID={testID ?? 'empty-state'}>
      <Text variant="titleMedium" style={styles.emptyTitle}>
        {title}
      </Text>
      {description ? (
        <Text
          variant="bodyMedium"
          style={[styles.message, { color: theme.colors.onSurfaceVariant }]}
        >
          {description}
        </Text>
      ) : null}
      {actionLabel && onAction ? (
        <Button mode="outlined" onPress={onAction} style={styles.actionButton}>
          {actionLabel}
        </Button>
      ) : null}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: 24,
    gap: 12,
  },
  message: {
    textAlign: 'center',
  },
  errorText: {
    textAlign: 'center',
    fontWeight: '600',
  },
  emptyTitle: {
    textAlign: 'center',
    fontWeight: '600',
  },
  actionButton: {
    marginTop: 8,
  },
});
