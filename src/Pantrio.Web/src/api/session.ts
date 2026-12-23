import { queryOptions } from '@tanstack/react-query';
import { ApiError, apiRequest } from './client';

export const sessionQueryKey = ['session'] as const;

export async function getSession() {
  try {
    await apiRequest('/api/auth/session', { allowUnauthorized: true });
    return true;
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      return false;
    }
    throw error;
  }
}

export const sessionQueryOptions = queryOptions({
  queryKey: sessionQueryKey,
  queryFn: getSession,
  staleTime: 0,
});

export async function login(password: string) {
  await apiRequest('/api/auth/login', {
    method: 'POST',
    body: { password },
    allowUnauthorized: true,
  });
}

export async function logout() {
  await apiRequest('/api/auth/logout', {
    method: 'POST',
    allowUnauthorized: true,
  });
}
