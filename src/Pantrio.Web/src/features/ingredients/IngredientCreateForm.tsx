import { useMutation } from '@tanstack/react-query';
import { createIngredient, type Ingredient } from '@/api/ingredients';
import { IngredientNameForm } from './IngredientNameForm';

interface IngredientCreateFormProps {
  ingredients: ReadonlyArray<Ingredient>;
}

export function IngredientCreateForm({ ingredients }: IngredientCreateFormProps) {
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
      ingredients={ingredients}
      onSubmit={async (name) => {
        await createMutation.mutateAsync({ name });
      }}
    />
  );
}
