import React, { useState } from 'react';
import { KeyboardAvoidingView, Platform, ScrollView, StyleSheet } from 'react-native';
import { useRouter, type Href } from 'expo-router';
import { Button, Card, HelperText, Text, TextInput, useTheme } from 'react-native-paper';
import { SafeAreaView } from 'react-native-safe-area-context';
import { useQueryClient } from '@tanstack/react-query';
import { ApiClientError } from '@dojomaster/shared/client';
import { translate, translateApiError } from '@dojomaster/shared/i18n';
import { sanitizePassword } from '@dojomaster/shared/sanitizers';
import type { AuthTokenResponse } from '@dojomaster/shared/types';
import { useAuth } from '@/providers/AuthContext';

export default function FirstAccessScreen() {
  const router = useRouter();
  const theme = useTheme();
  const queryClient = useQueryClient();
  const { apiClient, tokenStorage, refreshCurrentUser, getRoleHomePath, logout } = useAuth();

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleSubmit = async () => {
    setErrorMessage(null);
    const cleanedCurrent = sanitizePassword(currentPassword);
    const cleanedNew = sanitizePassword(newPassword);
    const cleanedConfirm = sanitizePassword(confirmPassword);

    if (!cleanedCurrent || !cleanedNew || !cleanedConfirm) {
      setErrorMessage(translate('auth.requiredFields'));
      return;
    }

    if (cleanedNew !== cleanedConfirm) {
      setErrorMessage(translate('auth.passwordMismatch'));
      return;
    }

    setSubmitting(true);
    try {
      const tokens = await apiClient.post<AuthTokenResponse>('/api/auth/change-initial-password', {
        currentPassword: cleanedCurrent,
        newPassword: cleanedNew,
      });

      await tokenStorage.setTokens(tokens);
      queryClient.clear();
      const updatedUser = await refreshCurrentUser();
      router.replace(getRoleHomePath(updatedUser?.role) as Href);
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
    <SafeAreaView style={[styles.safeArea, { backgroundColor: theme.colors.background }]}>
      <KeyboardAvoidingView
        behavior={Platform.OS === 'ios' ? 'padding' : undefined}
        style={styles.flex}
      >
        <ScrollView
          contentContainerStyle={styles.scrollContent}
          keyboardShouldPersistTaps="handled"
        >
          <Card mode="elevated">
            <Card.Content style={styles.content}>
              <Text variant="headlineSmall" style={styles.title}>
                {translate('auth.firstAccessTitle')}
              </Text>
              <Text variant="bodyMedium" style={styles.subtitle}>
                {translate('auth.firstAccessSubtitle')}
              </Text>

              {errorMessage ? (
                <HelperText type="error" visible>
                  {errorMessage}
                </HelperText>
              ) : null}

              <TextInput
                mode="outlined"
                label={translate('auth.currentTempPasswordLabel')}
                value={currentPassword}
                onChangeText={setCurrentPassword}
                secureTextEntry
                autoCapitalize="none"
              />
              <TextInput
                mode="outlined"
                label={translate('auth.newPasswordLabel')}
                value={newPassword}
                onChangeText={setNewPassword}
                secureTextEntry
                autoCapitalize="none"
              />
              <TextInput
                mode="outlined"
                label={translate('auth.confirmPasswordLabel')}
                value={confirmPassword}
                onChangeText={setConfirmPassword}
                secureTextEntry
                autoCapitalize="none"
              />

              <Button
                mode="contained"
                onPress={handleSubmit}
                loading={submitting}
                disabled={submitting}
                style={styles.submit}
              >
                {translate('auth.firstAccessSubmit')}
              </Button>

              <Button
                mode="text"
                onPress={async () => {
                  await logout();
                  router.replace('/login' as Href);
                }}
              >
                {translate('common.logout')}
              </Button>
            </Card.Content>
          </Card>
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  safeArea: { flex: 1 },
  flex: { flex: 1 },
  scrollContent: { flexGrow: 1, justifyContent: 'center', padding: 16 },
  content: { gap: 12 },
  title: { fontWeight: '700', textAlign: 'center' },
  subtitle: { textAlign: 'center', marginBottom: 4 },
  submit: { marginTop: 8 },
});
