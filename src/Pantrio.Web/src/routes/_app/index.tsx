import { createFileRoute } from '@tanstack/react-router';
import { Card, CardContent, CardHeader } from '@/components/ui/card';

export const Route = createFileRoute('/_app/')({
  component: HomePage,
});

function HomePage() {
  return (
    <section className="w-full max-w-[680px]" aria-labelledby="home-title">
      <Card className="gap-0 rounded-3xl border border-border py-8 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0 sm:py-11">
        <CardHeader className="gap-0 px-7 sm:px-11">
          <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Home</p>
          <h1
            id="home-title"
            className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
          >
            Your kitchen at a glance
          </h1>
        </CardHeader>
        <CardContent className="px-7 sm:px-11">
          <p className="mt-3 text-base text-muted-foreground">
            You are signed in. Recipes, inventory, and cooking ideas will appear here as Pantrio grows.
          </p>
        </CardContent>
      </Card>
    </section>
  );
}
