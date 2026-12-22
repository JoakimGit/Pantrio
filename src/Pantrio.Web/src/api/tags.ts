import { queryOptions } from '@tanstack/react-query';
import { apiRequest } from './client';

export interface Tag {
  id: string;
  name: string;
}

export const tagsQueryKey = ['tags'] as const;

export function getTags() {
  return apiRequest<Tag[]>('/api/tags');
}

export const tagsQueryOptions = queryOptions({
  queryKey: tagsQueryKey,
  queryFn: getTags,
});

export function createTag(name: string) {
  return apiRequest<Tag>('/api/tags', {
    method: 'POST',
    body: { name },
  });
}

export function renameTag(id: string, name: string) {
  return apiRequest<Tag>(`/api/tags/${id}`, {
    method: 'PATCH',
    body: { name },
  });
}

export function deleteTag(id: string) {
  return apiRequest<void>(`/api/tags/${id}`, {
    method: 'DELETE',
  });
}
