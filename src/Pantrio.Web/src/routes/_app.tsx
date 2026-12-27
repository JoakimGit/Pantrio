import { useEffect } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { createFileRoute, Link, Outlet, redirect, useLocation, useRouter } from '@tanstack/react-router';
import { logout, sessionQueryOptions } from '@/api/session';
import { BrandMark } from '@/components/BrandMark';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';

export const Route = createFileRoute('/_app')({
  beforeLoad: async ({ context, location }) => {
    const authenticated = await context.queryClient.query({ ...sessionQueryOptions, staleTime: 'static' });
    if (!authenticated) {
      throw redirect({ to: '/login', search: { redirect: location.href } });
    }
  },
  component: AppShell,
});

function contentWidthClass(pathname: string) {
  if (/^\/recipes\/(?:new|[^/]+\/edit)\/?$/.test(pathname)) {
    return 'max-w-[1120px]';
  }
  if (/^\/(?:recipes|cook)\/?$/.test(pathname)) {
    return 'max-w-[1280px]';
  }
  return 'max-w-[960px]';
}

function AppShell() {
  const router = useRouter();
  const location = useLocation();
  const queryClient = useQueryClient();
  const session = useQuery({ ...sessionQueryOptions, enabled: false });

  useEffect(() => {
    if (session.data !== false) {
      return;
    }

    router.navigate({
      to: '/login',
      search: { redirect: location.href },
      replace: true,
    });
  }, [location.href, router, session.data]);

  const logoutMutation = useMutation({
    mutationFn: logout,
    onSuccess: () => {
      queryClient.clear();
      void router.navigate({ to: '/login', replace: true });
    },
  });

  return (
    <div className="flex min-h-dvh flex-col">
      <header className="flex items-center justify-between gap-4 border-b border-border bg-card/85 px-5 py-4 backdrop-blur-md sm:px-10">
        <div className="flex items-center gap-4">
          <Link to="/" className="inline-flex items-center gap-2.5 font-heading text-xl font-bold text-foreground">
            <BrandMark className="size-8 rounded-xl text-base shadow-none" />
            <span>Pantrio</span>
          </Link>
          <nav aria-label="Main" className="flex items-center gap-1">
            <Link
              to="/recipes"
              className="rounded-lg px-3 py-1.5 text-sm font-medium text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
              activeProps={{ className: 'bg-secondary text-secondary-foreground' }}
            >
              Recipes
            </Link>
            <Link
              to="/cook"
              className="rounded-lg px-3 py-1.5 text-sm font-medium text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
              activeProps={{ className: 'bg-secondary text-secondary-foreground' }}
            >
              Cookables
            </Link>
            <Link
              to="/inventory"
              className="rounded-lg px-3 py-1.5 text-sm font-medium text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
              activeProps={{ className: 'bg-secondary text-secondary-foreground' }}
            >
              Inventory
            </Link>
            <Link
              to="/ingredients"
              className="rounded-lg px-3 py-1.5 text-sm font-medium text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
              activeProps={{ className: 'bg-secondary text-secondary-foreground' }}
            >
              Ingredients
            </Link>
            <Link
              to="/tags"
              className="rounded-lg px-3 py-1.5 text-sm font-medium text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
              activeProps={{ className: 'bg-secondary text-secondary-foreground' }}
            >
              Tags
            </Link>
          </nav>
        </div>
        <Button
          type="button"
          variant="outline"
          className="h-9 rounded-xl border-border px-4 hover:bg-accent hover:text-accent-foreground"
          disabled={logoutMutation.isPending}
          onClick={() => {
            logoutMutation.mutate();
          }}
        >
          {logoutMutation.isPending ? 'Signing out…' : 'Sign out'}
        </Button>
      </header>
      <main
        className={`mx-auto w-full px-5 py-8 sm:px-10 sm:py-14 ${contentWidthClass(location.pathname)}`}
      >
        {logoutMutation.isError ? (
          <Alert variant="destructive" className="mb-4 rounded-xl border-destructive/25 bg-destructive/5">
            <AlertDescription className="text-destructive">
              Could not sign out. Check your connection and try again.
            </AlertDescription>
          </Alert>
        ) : null}
        <Outlet />
      </main>
    </div>
  );
}
