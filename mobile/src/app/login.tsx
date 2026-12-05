import React from 'react';
import { KeyboardAvoidingView, Platform, ScrollView, StyleSheet } from 'react-native';
import { useRouter, type Href } from 'expo-router';
import { useTheme } from 'react-native-paper';
import { SafeAreaView } from 'react-native-safe-area-context';
import type { CurrentUserDto } from '@dojomaster/shared/types';
import { LoginForm } from '@/features/auth/components/LoginForm';
import { useAuth } from '@/providers/AuthContext';

export default function LoginScreen() {
  const router = useRouter();
  const theme = useTheme();
  const { getRoleHomePath } = useAuth();

  const handleLoginSuccess = (user: CurrentUserDto) => {
    const target = user.mustChangePassword ? '/primeiro-acesso' : getRoleHomePath(user.role);
    router.replace(target as Href);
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
          <LoginForm onSuccess={handleLoginSuccess} />
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  safeArea: {
    flex: 1,
  },
  flex: {
    flex: 1,
  },
  scrollContent: {
    flexGrow: 1,
    justifyContent: 'center',
    padding: 16,
  },
});
