import React from 'react';
import { Redirect, Stack, type Href } from 'expo-router';
import { LoadingState } from '@/components/ui/StateViews';
import { useAuth } from '@/providers/AuthContext';

export default function TeacherLayout() {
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

  if (user.role !== 'Teacher' && user.role !== 'Admin') {
    return <Redirect href={'/(portal)' as Href} />;
  }

  return <Stack screenOptions={{ headerShown: false }} />;
}
