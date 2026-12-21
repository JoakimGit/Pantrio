import { createFileRoute, redirect } from '@tanstack/react-router';
import { sessionQueryOptions } from '@/api/session';
import { LoginPage } from '@/features/auth/LoginPage';
import { validateLoginSearch } from '@/features/auth/loginSearch';
import { resolveRedirectTarget } from '@/redirect';

export const Route = createFileRoute('/login')({
  validateSearch: validateLoginSearch,
  beforeLoad: async ({ context, search }) => {
    const authenticated = await context.queryClient.query({ ...sessionQueryOptions, staleTime: 'static' });
    if (authenticated) {
      throw redirect({ href: resolveRedirectTarget(search.redirect), replace: true });
    }
  },
  component: LoginPage,
});
