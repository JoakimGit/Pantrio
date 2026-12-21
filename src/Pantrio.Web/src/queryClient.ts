import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query';
import { ApiError, SessionExpiredError } from './api/client';
import { sessionQueryKey } from './api/session';

function shouldRetry(failureCount: number, error: unknown): boolean {
  if (failureCount >= 2) {
    return false;
  }

  if (error instanceof ApiError) {
    return error.status === 0 || error.status >= 500;
  }

  return true;
}

function handleSessionExpired(error: unknown): void {
  if (!(error instanceof SessionExpiredError)) {
    return;
  }

  queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== sessionQueryKey[0] });
  queryClient.setQueryData(sessionQueryKey, false);
}

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      retry: shouldRetry,
    },
  },
  queryCache: new QueryCache({ onError: handleSessionExpired }),
  mutationCache: new MutationCache({
    onSuccess: () => {
      void queryClient.invalidateQueries();
    },
    onError: handleSessionExpired,
  }),
});
