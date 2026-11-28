import React from 'react';
import type { Metadata } from 'next';
import { AppRouterCacheProvider } from '@mui/material-nextjs/v15-appRouter';
import { AuthProvider } from '@/lib/auth/AuthContext';
import { I18nProvider } from '@/lib/i18n';
import { QueryProvider } from '@/lib/query/QueryProvider';
import { TenantThemeProvider } from '@/lib/theme/TenantThemeProvider';

export const metadata: Metadata = {
  title: 'DojoMaster',
  description: 'Plataforma white-label de gestão para academias de artes marciais',
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="pt-BR">
      <body>
        <AppRouterCacheProvider>
          <QueryProvider>
            <I18nProvider>
              <TenantThemeProvider>
                <AuthProvider>{children}</AuthProvider>
              </TenantThemeProvider>
            </I18nProvider>
          </QueryProvider>
        </AppRouterCacheProvider>
      </body>
    </html>
  );
}
