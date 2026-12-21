import type { ErrorComponentProps } from '@tanstack/react-router';
import { useRouter } from '@tanstack/react-router';
import { useQueryClient } from '@tanstack/react-query';
import { ApiError } from '@/api/client';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader } from '@/components/ui/card';

export function RouteError({ error, reset }: ErrorComponentProps) {
  const router = useRouter();
  const queryClient = useQueryClient();
  const isServerProblem = error instanceof ApiError && error.status >= 500;
  const message = isServerProblem
    ? 'The server ran into a problem while loading this page. Please try again.'
    : 'This page could not be loaded. Please try again.';

  async function retry() {
    await queryClient.resetQueries();
    reset();
    await router.invalidate();
  }

  return (
    <main className="flex min-h-dvh flex-col items-center justify-center px-5 py-8">
      <Card
        role="alert"
        className="w-full max-w-[480px] gap-0 rounded-3xl border border-border py-8 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0 sm:py-11"
      >
        <CardHeader className="gap-0 px-7 sm:px-11">
          <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Something went wrong</p>
          <h1 className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]">
            We could not load Pantrio
          </h1>
        </CardHeader>
        <CardContent className="px-7 sm:px-11">
          <p className="mt-3 text-base text-muted-foreground">{message}</p>
          <Button
            type="button"
            size="lg"
            className="mt-6 h-11 w-full rounded-xl text-base font-semibold"
            onClick={() => {
              void retry();
            }}
          >
            Try again
          </Button>
        </CardContent>
      </Card>
    </main>
  );
}
