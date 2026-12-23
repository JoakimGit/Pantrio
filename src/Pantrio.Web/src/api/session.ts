import { queryOptions } from '@tanstack/react-query';
import { ApiError, apiRequest } from './client';

export const sessionQueryKey = ['session'] as const;

export async function getSession() {
  try {
    await apiRequest<void>('/api/auth/session', { allowUnauthorized: true });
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

export function login(password: string) {
  return apiRequest<void>('/api/auth/login', {
    method: 'POST',
    body: { password },
    allowUnauthorized: true,
  });
}

export function logout() {
  return apiRequest<void>('/api/auth/logout', {
    method: 'POST',
    allowUnauthorized: true,
  });
}
