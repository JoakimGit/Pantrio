import { createFileRoute } from '@tanstack/react-router';
import { cookableQueryOptions } from '@/api/cookable';
import { CookablePage } from '@/features/cookable/CookablePage';

export const Route = createFileRoute('/_app/cook')({
  loader: async ({ context }) => {
    await context.queryClient.query({ ...cookableQueryOptions, staleTime: 'static' });
  },
  component: CookablePage,
});
