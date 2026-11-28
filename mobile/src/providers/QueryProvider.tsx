import React, { useState } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';

export interface QueryProviderProps {
  children: React.ReactNode;
  client?: QueryClient;
}

export function createAppQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: 1,
        staleTime: 30_000,
      },
      mutations: {
        retry: 0,
      },
    },
  });
}

export function QueryProvider({ children, client }: Readonly<QueryProviderProps>) {
  const [internalClient] = useState<QueryClient>(() => client ?? createAppQueryClient());

  return <QueryClientProvider client={client ?? internalClient}>{children}</QueryClientProvider>;
}
