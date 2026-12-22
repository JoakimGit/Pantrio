import { z } from 'zod';
import { ApiError } from '@/api/client';
export { errorMessage, firstErrorMessage } from '@/lib/formErrors';

const passwordSchema = z.string().refine((value) => value.trim().length > 0, {
  message: 'Password is required.',
});

export function validatePassword(value: string): string | undefined {
  const result = passwordSchema.safeParse(value);
  return result.success ? undefined : result.error.issues[0]?.message;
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
