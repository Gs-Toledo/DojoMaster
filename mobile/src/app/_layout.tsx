import React from 'react';
import { Stack } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { AuthProvider } from '@/providers/AuthContext';
import { QueryProvider } from '@/providers/QueryProvider';
import { TenantThemeProvider } from '@/providers/TenantThemeProvider';

export default function RootLayout() {
  return (
    <SafeAreaProvider>
      <QueryProvider>
        <TenantThemeProvider>
          <AuthProvider>
            <StatusBar style="dark" />
            <Stack screenOptions={{ headerShown: false }} />
          </AuthProvider>
        </TenantThemeProvider>
      </QueryProvider>
    </SafeAreaProvider>
  );
}
