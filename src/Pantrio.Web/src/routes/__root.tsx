import { createRootRouteWithContext, Outlet } from '@tanstack/react-router';
import type { QueryClient } from '@tanstack/react-query';

export const Route = createRootRouteWithContext<{
  queryClient: QueryClient;
}>()({
  component: RootLayout,
});

function RootLayout() {
  return (
    <div className="min-h-dvh bg-background bg-[radial-gradient(circle_at_12%_12%,rgba(47,107,79,0.14),transparent_42%),radial-gradient(circle_at_88%_82%,rgba(184,138,74,0.18),transparent_45%)] text-foreground antialiased">
      <Outlet />
    </div>
  );
}
