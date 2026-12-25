import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { deleteTag, renameTag, type Tag } from '@/api/tags';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { TagNameForm } from './TagNameForm';

type TagRowMode = 'view' | 'rename' | 'confirmDelete';

interface TagRowProps {
  tag: Tag;
  tags: ReadonlyArray<Tag>;
}

export function TagRow({ tag, tags }: TagRowProps) {
  const [mode, setMode] = useState<TagRowMode>('view');

  const renameMutation = useMutation({ mutationFn: renameTag });
  const deleteMutation = useMutation({
    mutationFn: () => deleteTag({ id: tag.id }),
  });

  return (
    <li className="flex flex-col gap-3 py-3 first:pt-0 last:pb-0">
      {mode === 'confirmDelete' ? (
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <p className="text-sm text-foreground">
            Delete tag &quot;{tag.name}&quot;? This removes it from all recipes.
          </p>
          <div className="flex items-center gap-2">
            <Button
              type="button"
              variant="destructive"
              disabled={deleteMutation.isPending}
              onClick={() => {
                deleteMutation.mutate();
              }}
            >
              {deleteMutation.isPending ? 'Deleting…' : 'Confirm delete'}
            </Button>
            <Button
              type="button"
              variant="outline"
              disabled={deleteMutation.isPending}
              onClick={() => {
                setMode('view');
              }}
            >
              Cancel
            </Button>
          </div>
          {deleteMutation.isError ? (
            <Alert variant="destructive" className="rounded-xl border-destructive/25 bg-destructive/5">
              <AlertDescription className="text-destructive">
                Could not delete tag. Check your connection and try again.
              </AlertDescription>
            </Alert>
          ) : null}
        </div>
      ) : (
        <div className="flex items-center justify-between gap-3">
          <span className="text-base font-medium text-foreground">{tag.name}</span>
          <div className="flex items-center gap-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              aria-label={`Rename ${tag.name}`}
              onClick={() => {
                setMode('rename');
              }}
            >
              Rename
            </Button>
            <Button
              type="button"
              variant="destructive"
              size="sm"
              aria-label={`Delete ${tag.name}`}
              onClick={() => {
                setMode('confirmDelete');
              }}
            >
              Delete
            </Button>
          </div>
        </div>
      )}

      <Dialog
        open={mode === 'rename'}
        onOpenChange={(open) => {
          if (!open) {
            setMode('view');
          }
        }}
      >
        <DialogContent className="rounded-3xl p-6 sm:max-w-lg sm:p-7">
          <DialogHeader className="gap-2">
            <DialogTitle className="font-heading text-xl">Rename {tag.name}</DialogTitle>
            <DialogDescription>
              Renaming a tag updates it everywhere it is used.
            </DialogDescription>
          </DialogHeader>
          <TagNameForm
            formLabel={`Rename ${tag.name}`}
            nameLabel="Name"
            initialName={tag.name}
            tags={tags}
            submitLabel="Save"
            busySubmitLabel="Saving…"
            onSubmit={async (name) => {
              await renameMutation.mutateAsync({ id: tag.id, name });
            }}
            onSuccess={() => {
              setMode('view');
            }}
            onCancel={() => {
              setMode('view');
            }}
          />
        </DialogContent>
      </Dialog>
    </li>
  );
}
