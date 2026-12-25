import { useMutation } from '@tanstack/react-query';
import type { Ingredient } from '@/api/ingredients';
import { createInventoryItem } from '@/api/inventory';
import { addedInventoryFeedback, mergedInventoryFeedback } from './inventoryDisplay';
import { InventoryItemForm } from './InventoryItemForm';

interface InventoryCreateFormProps {
  ingredients: ReadonlyArray<Ingredient>;
  onFeedback: (message: string) => void;
  onSuccess?: () => void;
  onCancel?: () => void;
}

export function InventoryCreateForm({
  ingredients,
  onFeedback,
  onSuccess,
  onCancel,
}: InventoryCreateFormProps) {
  const createMutation = useMutation({ mutationFn: createInventoryItem });

  return (
    <InventoryItemForm
      formLabel="Add inventory item"
      ingredients={ingredients}
      submitLabel="Add item"
      busySubmitLabel="Adding…"
      onSubmit={async (input) => {
        const result = await createMutation.mutateAsync(input);
        onFeedback(
          result.merged ? mergedInventoryFeedback(result.item) : addedInventoryFeedback(result.item),
        );
      }}
      onSuccess={onSuccess}
      onCancel={onCancel}
    />
  );
}
