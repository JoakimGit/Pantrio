import { queryOptions } from '@tanstack/react-query';
import { z } from 'zod';
import { apiRequest } from './client';

export const tagSchema = z.object({
  id: z.uuid(),
  name: z.string(),
});

const tagsSchema = z.array(tagSchema);

export type Tag = z.infer<typeof tagSchema>;

export const tagsQueryKey = ['tags'] as const;

export async function getTags() {
  return tagsSchema.parse(await apiRequest('/api/tags'));
}

export const tagsQueryOptions = queryOptions({
  queryKey: tagsQueryKey,
  queryFn: getTags,
});

export async function createTag({ name }: Pick<Tag, 'name'>) {
  return tagSchema.parse(
    await apiRequest('/api/tags', {
      method: 'POST',
      body: { name },
    }),
  );
}

export async function renameTag({ id, name }: Pick<Tag, 'id' | 'name'>) {
  return tagSchema.parse(
    await apiRequest(`/api/tags/${id}`, {
      method: 'PATCH',
      body: { name },
    }),
  );
}

export async function deleteTag({ id }: Pick<Tag, 'id'>) {
  await apiRequest(`/api/tags/${id}`, {
    method: 'DELETE',
  });
}
