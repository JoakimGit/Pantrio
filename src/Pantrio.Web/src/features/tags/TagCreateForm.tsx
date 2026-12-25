import { useMutation } from '@tanstack/react-query';
import { createTag, type Tag } from '@/api/tags';
import { TagNameForm } from './TagNameForm';

interface TagCreateFormProps {
  tags: ReadonlyArray<Tag>;
  onSuccess?: () => void;
  onCancel?: () => void;
}

export function TagCreateForm({ tags, onSuccess, onCancel }: TagCreateFormProps) {
  const createMutation = useMutation({
    mutationFn: createTag,
  });

  return (
    <TagNameForm
      formLabel="Create tag"
      nameLabel="New tag name"
      namePlaceholder="e.g. Dinner"
      initialName=""
      tags={tags}
      submitLabel="Add tag"
      busySubmitLabel="Adding…"
      onSubmit={async (name) => {
        await createMutation.mutateAsync({ name });
      }}
      onSuccess={onSuccess}
      onCancel={onCancel}
    />
  );
}
