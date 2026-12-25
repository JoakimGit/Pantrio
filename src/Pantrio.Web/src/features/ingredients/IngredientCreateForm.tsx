import { useMutation } from '@tanstack/react-query';
import { createIngredient } from '@/api/ingredients';
import { IngredientNameForm } from './IngredientNameForm';

interface IngredientCreateFormProps {
  onSuccess?: () => void;
  onCancel?: () => void;
}

export function IngredientCreateForm({ onSuccess, onCancel }: IngredientCreateFormProps) {
  const createMutation = useMutation({
    mutationFn: createIngredient,
  });

  return (
    <IngredientNameForm
      formLabel="Create ingredient"
      nameLabel="New ingredient name"
      namePlaceholder="e.g. Tomato"
      initialName=""
      submitLabel="Add ingredient"
      busySubmitLabel="Adding…"
      onSubmit={async (name) => {
        await createMutation.mutateAsync({ name });
      }}
      onSuccess={onSuccess}
      onCancel={onCancel}
    />
  );
}
