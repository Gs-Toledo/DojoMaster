import React from 'react';
import { Redirect, Stack, type Href } from 'expo-router';
import { LoadingState } from '@/components/ui/StateViews';
import { useAuth } from '@/providers/AuthContext';

export default function PortalLayout() {
  const { user, isLoading } = useAuth();

  if (isLoading) {
    return <LoadingState />;
  }

  if (!user) {
    return <Redirect href={'/login' as Href} />;
  }

  if (user.mustChangePassword) {
    return <Redirect href={'/primeiro-acesso' as Href} />;
  }

  return <Stack screenOptions={{ headerShown: false }} />;
}
