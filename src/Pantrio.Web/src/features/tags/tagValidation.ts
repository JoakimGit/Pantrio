import { z } from 'zod';
import { ApiError } from '@/api/client';
import type { Tag } from '@/api/tags';

export { errorMessage, firstErrorMessage } from '@/lib/formErrors';

const tagNameSchema = z
  .string()
  .trim()
  .min(1, 'Name is required.')
  .max(100, 'Name must be 100 characters or fewer.');

export function validateTagName(value: string) {
  const result = tagNameSchema.safeParse(value);
  return result.success ? undefined : result.error.issues[0]?.message;
}

type TagError =
  | { kind: 'field'; field: 'name'; message: string }
  | { kind: 'form'; message: string };

export function describeTagError({ error, tags }: { error: unknown; tags: ReadonlyArray<Tag> }) {
  if (error instanceof ApiError) {
    if (error.status === 409) {
      const existingId = error.existingId;
      const existing = existingId ? tags.find((tag) => tag.id === existingId) : undefined;
      if (existing) {
        return {
          kind: 'form',
          message: `A tag named "${existing.name}" already exists.`,
        } satisfies TagError;
      }
      return {
        kind: 'form',
        message: error.detail ?? 'A tag with this name already exists.',
      } satisfies TagError;
    }
    if (error.status === 400) {
      return {
        kind: 'field',
        field: 'name',
        message: error.fieldErrors.name?.[0] ?? error.title,
      } satisfies TagError;
    }
    return { kind: 'form', message: `Could not save tag: ${error.title}` } satisfies TagError;
  }
  return {
    kind: 'form',
    message: 'Unable to reach the server. Check your connection and try again.',
  } satisfies TagError;
}
