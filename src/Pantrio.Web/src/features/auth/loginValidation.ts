import { z } from 'zod';
import { ApiError } from '@/api/client';
export { errorMessage, firstErrorMessage } from '@/lib/formErrors';

const passwordSchema = z.string().refine((value) => value.trim().length > 0, {
  message: 'Password is required.',
});

export function validatePassword(value: string) {
  const result = passwordSchema.safeParse(value);
  return result.success ? undefined : result.error.issues[0]?.message;
}

type LoginError =
  | { kind: 'field'; field: 'password'; message: string }
  | { kind: 'form'; message: string };

export function describeLoginError(error: unknown) {
  if (error instanceof ApiError) {
    if (error.status === 400) {
      return {
        kind: 'field',
        field: 'password',
        message: error.fieldErrors.password?.[0] ?? error.title,
      } satisfies LoginError;
    }
    if (error.status === 401) {
      return { kind: 'form', message: 'Incorrect password. Try again.' } satisfies LoginError;
    }
    if (error.status === 429) {
      const retryDelay = error.retryAfterSeconds
        ? ` Try again in ${error.retryAfterSeconds} seconds.`
        : ' Try again later.';
      return { kind: 'form', message: `Too many sign-in attempts.${retryDelay}` } satisfies LoginError;
    }
    return { kind: 'form', message: `Sign in failed: ${error.title}` } satisfies LoginError;
  }
  return {
    kind: 'form',
    message: 'Unable to reach the server. Check your connection and try again.',
  } satisfies LoginError;
}
