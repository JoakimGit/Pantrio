import { createFileRoute } from '@tanstack/react-router';
import { tagsQueryOptions } from '@/api/tags';
import { TagsPage } from '@/features/tags/TagsPage';

export const Route = createFileRoute('/_app/tags')({
  loader: async ({ context }) => {
    await context.queryClient.query({ ...tagsQueryOptions, staleTime: 'static' });
  },
  component: TagsPage,
});
