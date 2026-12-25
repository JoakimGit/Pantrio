import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { archiveIngredient, restoreIngredient, updateIngredient, type Ingredient } from '@/api/ingredients';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { IngredientNameForm } from './IngredientNameForm';

interface IngredientRowProps {
  ingredient: Ingredient;
}

export function IngredientRow({ ingredient }: IngredientRowProps) {
  const [editing, setEditing] = useState(false);

  const updateMutation = useMutation({ mutationFn: updateIngredient });
  const archiveMutation = useMutation({ mutationFn: archiveIngredient });
  const restoreMutation = useMutation({ mutationFn: restoreIngredient });
  const toggleMutation = ingredient.archived ? restoreMutation : archiveMutation;

  return (
    <li className="flex flex-col gap-3 py-4 first:pt-0 last:pb-0">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-base font-medium text-foreground">{ingredient.name}</span>
          {ingredient.archived ? (
            <span className="rounded-full bg-muted px-2 py-0.5 text-xs font-medium text-muted-foreground">
              Archived
            </span>
          ) : null}
        </div>
        <div className="flex items-center gap-2">
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="h-9 rounded-xl px-3"
            aria-label={`Edit ${ingredient.name}`}
            onClick={() => {
              setEditing(true);
            }}
          >
            Edit
          </Button>
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="h-9 rounded-xl px-3"
            aria-label={`${ingredient.archived ? 'Restore' : 'Archive'} ${ingredient.name}`}
            disabled={toggleMutation.isPending}
            onClick={() => {
              toggleMutation.mutate({ id: ingredient.id });
            }}
          >
            {ingredient.archived ? 'Restore' : 'Archive'}
          </Button>
        </div>
      </div>
      {toggleMutation.isError ? (
        <Alert variant="destructive" className="rounded-xl border-destructive/25 bg-destructive/5">
          <AlertDescription className="text-destructive">
            Could not {ingredient.archived ? 'restore' : 'archive'} ingredient. Check your connection and try
            again.
          </AlertDescription>
        </Alert>
      ) : null}

      <Dialog open={editing} onOpenChange={setEditing}>
        <DialogContent className="rounded-3xl p-6 sm:max-w-lg sm:p-7">
          <DialogHeader className="gap-2">
            <DialogTitle className="font-heading text-xl">Edit {ingredient.name}</DialogTitle>
            <DialogDescription>
              Rename the ingredient across the catalog. Names are compared without regard to letter
              case.
            </DialogDescription>
          </DialogHeader>
          <IngredientNameForm
            formLabel={`Edit ${ingredient.name}`}
            nameLabel="Name"
            initialName={ingredient.name}
            submitLabel="Save"
            busySubmitLabel="Saving…"
            onSubmit={async (name) => {
              await updateMutation.mutateAsync({ id: ingredient.id, name });
            }}
            onSuccess={() => {
              setEditing(false);
            }}
            onCancel={() => {
              setEditing(false);
            }}
          />
        </DialogContent>
      </Dialog>
    </li>
  );
}
