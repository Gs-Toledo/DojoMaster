import React, { useEffect, useRef, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { Avatar, Button, Card, HelperText, Text, TextInput, useTheme } from 'react-native-paper';
import { ApiClientError } from '@dojomaster/shared/client';
import { translate, translateApiError } from '@dojomaster/shared/i18n';
import type { CurrentUserDto } from '@dojomaster/shared/types';
import { useAuth } from '@/providers/AuthContext';
import { useTenantTheme } from '@/providers/TenantThemeProvider';

export interface LoginFormProps {
  onSuccess?: (user: CurrentUserDto) => void;
}

export function LoginForm({ onSuccess }: Readonly<LoginFormProps>) {
  const theme = useTheme();
  const { login, academySlug: savedSlug } = useAuth();
  const { branding, loadBrandingBySlug, isLoadingBranding } = useTenantTheme();

  const [academySlug, setAcademySlug] = useState(savedSlug ?? '');
  const hasEditedSlugRef = useRef(false);
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  useEffect(() => {
    if (savedSlug && !hasEditedSlugRef.current) {
      setAcademySlug(savedSlug);
    }
  }, [savedSlug]);

  const handleAcademySlugChange = (value: string) => {
    hasEditedSlugRef.current = true;
    setAcademySlug(value);
  };

  const handleLoadBranding = async () => {
    const trimmed = academySlug.trim();
    if (trimmed.length < 2) {
      return;
    }

    setErrorMessage(null);
    const loaded = await loadBrandingBySlug(trimmed);
    if (!loaded) {
      setErrorMessage(translate('auth.academyNotFound'));
    }
  };

  const handleSubmit = async () => {
    setErrorMessage(null);

    if (!academySlug.trim() || !identifier.trim() || !password) {
      setErrorMessage(translate('auth.requiredFields'));
      return;
    }

    setSubmitting(true);
    try {
      const user = await login(academySlug, identifier, password);
      onSuccess?.(user);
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

  const academyTitle = branding?.name || translate('common.appName');
  const academySubtitle = branding?.addressDisplay || translate('auth.subtitle');

  return (
    <Card mode="elevated" style={styles.card}>
      <Card.Content style={styles.content}>
        <View style={styles.header}>
          {branding?.logoUrl ? (
            <Avatar.Image size={64} source={{ uri: branding.logoUrl }} />
          ) : (
            <Avatar.Icon
              size={64}
              icon="karate"
              style={{ backgroundColor: theme.colors.primary }}
              color="#FFFFFF"
            />
          )}
          <Text variant="headlineSmall" style={styles.title} testID="academy-title">
            {academyTitle}
          </Text>
          <Text
            variant="bodyMedium"
            style={[styles.subtitle, { color: theme.colors.onSurfaceVariant }]}
          >
            {academySubtitle}
          </Text>
        </View>

        {errorMessage ? (
          <HelperText type="error" visible style={styles.errorBanner} testID="login-error">
            {errorMessage}
          </HelperText>
        ) : null}

        <View style={styles.form}>
          <TextInput
            mode="outlined"
            label={translate('auth.academySlugLabel')}
            placeholder={translate('auth.academySlugPlaceholder')}
            value={academySlug}
            onChangeText={handleAcademySlugChange}
            onBlur={handleLoadBranding}
            autoCapitalize="none"
            autoCorrect={false}
            testID="input-academy-slug"
          />

          <Button
            mode="outlined"
            onPress={handleLoadBranding}
            loading={isLoadingBranding}
            disabled={isLoadingBranding || academySlug.trim().length < 2}
            testID="button-load-branding"
          >
            {translate('auth.loadBranding')}
          </Button>

          <TextInput
            mode="outlined"
            label={translate('auth.identifierLabel')}
            placeholder={translate('auth.identifierPlaceholder')}
            value={identifier}
            onChangeText={setIdentifier}
            autoCapitalize="none"
            autoCorrect={false}
            keyboardType="email-address"
            testID="input-identifier"
          />

          <TextInput
            mode="outlined"
            label={translate('auth.passwordLabel')}
            value={password}
            onChangeText={setPassword}
            secureTextEntry={!showPassword}
            autoCapitalize="none"
            autoCorrect={false}
            right={
              <TextInput.Icon
                icon={showPassword ? 'eye-off' : 'eye'}
                onPress={() => setShowPassword((prev) => !prev)}
              />
            }
            testID="input-password"
          />

          <Button
            mode="contained"
            onPress={handleSubmit}
            loading={submitting}
            disabled={submitting}
            style={styles.submitButton}
            buttonColor={theme.colors.primary}
            testID="button-login-submit"
          >
            {submitting ? translate('auth.submitting') : translate('auth.submit')}
          </Button>
        </View>
      </Card.Content>
    </Card>
  );
}

const styles = StyleSheet.create({
  card: {
    width: '100%',
    maxWidth: 420,
    alignSelf: 'center',
  },
  content: {
    paddingVertical: 24,
    paddingHorizontal: 20,
    gap: 16,
  },
  header: {
    alignItems: 'center',
    gap: 8,
    marginBottom: 8,
  },
  title: {
    fontWeight: '700',
    textAlign: 'center',
  },
  subtitle: {
    textAlign: 'center',
  },
  errorBanner: {
    fontSize: 13,
    textAlign: 'center',
  },
  form: {
    gap: 12,
  },
  submitButton: {
    marginTop: 8,
  },
});
