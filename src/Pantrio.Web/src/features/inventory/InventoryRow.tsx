import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import type { Ingredient } from '@/api/ingredients';
import { deleteInventoryItem, updateInventoryItem, type InventoryItem } from '@/api/inventory';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  deletedInventoryFeedback,
  expirationSummary,
  formatQuantity,
  inventoryItemLabel,
  mergedInventoryFeedback,
  updatedInventoryFeedback,
} from './inventoryDisplay';
import { InventoryItemForm } from './InventoryItemForm';

type InventoryRowMode = 'view' | 'confirmDelete';

interface InventoryRowProps {
  item: InventoryItem;
  ingredients: ReadonlyArray<Ingredient>;
  onFeedback: (message: string) => void;
}

export function InventoryRow({ item, ingredients, onFeedback }: InventoryRowProps) {
  const [mode, setMode] = useState<InventoryRowMode>('view');
  const [editing, setEditing] = useState(false);
  const label = inventoryItemLabel(item);
  const expiration = expirationSummary(item);

  const updateMutation = useMutation({ mutationFn: updateInventoryItem });
  const deleteMutation = useMutation({ mutationFn: deleteInventoryItem });

  return (
    <li className="flex flex-col gap-3 py-4 first:pt-0 last:pb-0">
      {mode === 'confirmDelete' ? (
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <p className="text-sm text-foreground">Remove {label} from inventory?</p>
          <div className="flex items-center gap-2">
            <Button
              type="button"
              variant="destructive"
              disabled={deleteMutation.isPending}
              onClick={() => {
                deleteMutation.mutate(
                  { id: item.id },
                  {
                    onSuccess: () => {
                      onFeedback(deletedInventoryFeedback(item));
                    },
                  },
                );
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
                Could not delete inventory item. Check your connection and try again.
              </AlertDescription>
            </Alert>
          ) : null}
        </div>
      ) : (
        <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
          <div className="grid gap-1">
            <div className="flex flex-wrap items-center gap-2">
              <span className="text-base font-medium text-foreground">{item.ingredientName}</span>
              <span className="rounded-full bg-secondary px-2.5 py-0.5 text-sm font-medium text-secondary-foreground">
                {formatQuantity(item.quantity)} {item.unit}
              </span>
            </div>
            {expiration ? (
              <p className="text-sm text-muted-foreground">{expiration}</p>
            ) : null}
          </div>
          <div className="flex items-center gap-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="h-9 rounded-xl px-3"
              aria-label={`Edit ${label}`}
              onClick={() => {
                setEditing(true);
              }}
            >
              Edit
            </Button>
            <Button
              type="button"
              variant="destructive"
              size="sm"
              className="h-9 rounded-xl px-3"
              aria-label={`Delete ${label}`}
              onClick={() => {
                setMode('confirmDelete');
              }}
            >
              Delete
            </Button>
          </div>
        </div>
      )}

      <Dialog open={editing} onOpenChange={setEditing}>
        <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto rounded-3xl p-6 sm:max-w-2xl sm:p-7">
          <DialogHeader className="gap-2">
            <DialogTitle className="font-heading text-xl">Edit {item.ingredientName}</DialogTitle>
            <DialogDescription>
              Update the quantity, unit, or expiration details. Matching items combine automatically.
            </DialogDescription>
          </DialogHeader>
          <InventoryItemForm
            formLabel={`Edit ${label}`}
            initialValues={{
              ingredientId: item.ingredientId,
              quantity: formatQuantity(item.quantity),
              unit: item.unit,
              expirationDate: item.expirationDate ?? '',
              expirationKind: item.expirationKind,
            }}
            ingredients={ingredients}
            submitLabel="Save"
            busySubmitLabel="Saving…"
            onSubmit={async (input) => {
              const result = await updateMutation.mutateAsync({ id: item.id, input });
              onFeedback(
                result.merged
                  ? mergedInventoryFeedback(result.item)
                  : updatedInventoryFeedback(result.item),
              );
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
