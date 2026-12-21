import { z } from 'zod';
import { ApiError } from '@/api/client';

const passwordSchema = z.string().refine((value) => value.trim().length > 0, {
  message: 'Password is required.',
});

export function validatePassword(value: string): string | undefined {
  const result = passwordSchema.safeParse(value);
  return result.success ? undefined : result.error.issues[0]?.message;
}

export function errorMessage(error: unknown): string | undefined {
  if (typeof error === 'string') {
    return error;
  }
  if (error && typeof error === 'object') {
    if ('message' in error && typeof error.message === 'string') {
      return error.message;
    }
    if ('form' in error) {
      return errorMessage(error.form);
    }
  }
  return undefined;
}

export function firstErrorMessage(errors: ReadonlyArray<unknown>): string | undefined {
  for (const error of errors) {
    const message = errorMessage(error);
    if (message) {
      return message;
    }
  }
  return undefined;
}

export interface LoginErrors {
  form?: string;
  password?: string;
}

export function describeLoginError(error: unknown): LoginErrors {
  if (error instanceof ApiError) {
    if (error.status === 400) {
      return { password: error.fieldErrors.password?.[0] ?? error.title };
    }
    if (error.status === 401) {
      return { form: 'Incorrect password. Try again.' };
    }
    if (error.status === 429) {
      const retryDelay = error.retryAfterSeconds
        ? ` Try again in ${error.retryAfterSeconds} seconds.`
        : ' Try again later.';
      return { form: `Too many sign-in attempts.${retryDelay}` };
    }
    return { form: `Sign in failed: ${error.title}` };
  }
  return { form: 'Unable to reach the server. Check your connection and try again.' };
}
