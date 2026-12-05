import React from 'react';
import { Redirect, type Href } from 'expo-router';
import { LoadingState } from '@/components/ui/StateViews';
import { useAuth } from '@/providers/AuthContext';

export default function IndexScreen() {
  const { user, isLoading, getRoleHomePath } = useAuth();

  if (isLoading) {
    return <LoadingState />;
  }

  const target = (
    user
      ? user.mustChangePassword
        ? '/primeiro-acesso'
        : getRoleHomePath(user.role)
      : '/login'
  ) as Href;
  return <Redirect href={target} />;
}
