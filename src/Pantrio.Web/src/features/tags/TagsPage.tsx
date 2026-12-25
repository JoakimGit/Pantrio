import { useMemo, useState } from 'react';
import { useSuspenseQuery } from '@tanstack/react-query';
import { PlusIcon } from 'lucide-react';
import { tagsQueryOptions } from '@/api/tags';
import { Button } from '@/components/ui/button';
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { TagCreateForm } from './TagCreateForm';
import { TagRow } from './TagRow';

export function TagsPage() {
  const { data: tags } = useSuspenseQuery(tagsQueryOptions);
  const [creating, setCreating] = useState(false);
  const sortedTags = useMemo(
    () => [...tags].sort((left, right) => left.name.localeCompare(right.name, undefined, { sensitivity: 'base' })),
    [tags],
  );

  return (
    <section aria-labelledby="tags-title" className="grid gap-6">
      <header>
        <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Organization</p>
        <h1
          id="tags-title"
          className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
        >
          Tags
        </h1>
        <p className="mt-3 max-w-[640px] text-base text-muted-foreground">
          Create labels to organize your recipes. Renaming a tag updates it everywhere it is used.
        </p>
      </header>

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardHeader className="gap-0 px-7">
          <CardTitle className="font-heading text-xl">Your tags</CardTitle>
          <CardAction>
            <Button
              type="button"
              className="h-10 rounded-xl px-4"
              onClick={() => {
                setCreating(true);
              }}
            >
              <PlusIcon />
              New tag
            </Button>
          </CardAction>
        </CardHeader>
        <CardContent className="px-7 pt-5">
          {sortedTags.length === 0 ? (
            <p className="text-sm text-muted-foreground">
              No tags yet. Add one to start organizing your recipes.
            </p>
          ) : (
            <ul aria-label="Tags" className="divide-y divide-border">
              {sortedTags.map((tag) => (
                <TagRow key={tag.id} tag={tag} tags={tags} />
              ))}
            </ul>
          )}
        </CardContent>
      </Card>

      <Dialog open={creating} onOpenChange={setCreating}>
        <DialogContent className="rounded-3xl p-6 sm:max-w-lg sm:p-7">
          <DialogHeader className="gap-2">
            <DialogTitle className="font-heading text-xl">Add a tag</DialogTitle>
            <DialogDescription>
              Names are trimmed and compared without regard to letter case.
            </DialogDescription>
          </DialogHeader>
          <TagCreateForm
            tags={tags}
            onSuccess={() => {
              setCreating(false);
            }}
            onCancel={() => {
              setCreating(false);
            }}
          />
        </DialogContent>
      </Dialog>
    </section>
  );
}
