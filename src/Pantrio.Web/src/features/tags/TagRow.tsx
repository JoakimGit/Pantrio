import { useState } from 'react';
import { useForm } from '@tanstack/react-form';
import { useMutation } from '@tanstack/react-query';
import { deleteTag, renameTag, type Tag } from '@/api/tags';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { describeTagError, errorMessage, firstErrorMessage, validateTagName } from './tagValidation';

type TagRowMode = 'view' | 'rename' | 'confirmDelete';

interface TagRowProps {
  tag: Tag;
  tags: ReadonlyArray<Tag>;
}

export function TagRow({ tag, tags }: TagRowProps) {
  const [mode, setMode] = useState<TagRowMode>('view');

  const deleteMutation = useMutation({
    mutationFn: () => deleteTag({ id: tag.id }),
  });

  return (
    <li className="flex flex-col gap-3 py-3 first:pt-0 last:pb-0">
      {mode === 'rename' ? (
        <RenameTagForm
          tag={tag}
          tags={tags}
          onDone={() => {
            setMode('view');
          }}
          onCancel={() => {
            setMode('view');
          }}
        />
      ) : mode === 'confirmDelete' ? (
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
    </li>
  );
}

interface RenameTagFormProps {
  tag: Tag;
  tags: ReadonlyArray<Tag>;
  onDone: () => void;
  onCancel: () => void;
}

function RenameTagForm({ tag, tags, onDone, onCancel }: RenameTagFormProps) {
  const renameMutation = useMutation({
    mutationFn: (name: string) => renameTag({ id: tag.id, name }),
  });

  const form = useForm({
    defaultValues: { name: tag.name },
    listeners: {
      onChange: ({ formApi }) => {
        formApi.setErrorMap({ onSubmit: { fields: {} } });
      },
    },
    onSubmit: async ({ value, formApi }) => {
      try {
        await renameMutation.mutateAsync(value.name.trim());
        onDone();
      } catch (error) {
        const onSubmitError = describeTagError({ error, tags });
        formApi.setErrorMap({
          onSubmit:
            onSubmitError.kind === 'field'
              ? { fields: { [onSubmitError.field]: onSubmitError.message } }
              : { form: onSubmitError.message, fields: {} },
        });
      }
    },
  });

  return (
    <form
      className="grid gap-3"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        event.stopPropagation();
        void form.handleSubmit();
      }}
    >
      <form.Field
        name="name"
        validators={{
          onChange: ({ value }) => validateTagName(value),
          onSubmit: ({ value }) => validateTagName(value),
        }}
      >
        {(field) => {
          const fieldError = firstErrorMessage(field.state.meta.errors);
          const hasError = Boolean(fieldError);
          return (
            <div className="grid gap-2">
              <Label htmlFor={`rename-tag-${tag.id}`} className="text-sm font-semibold">
                Rename {tag.name}
              </Label>
              <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
                <Input
                  id={`rename-tag-${tag.id}`}
                  name={field.name}
                  value={field.state.value}
                  aria-invalid={hasError || undefined}
                  aria-describedby={hasError ? `rename-tag-${tag.id}-error` : undefined}
                  onBlur={field.handleBlur}
                  onChange={(event) => {
                    field.handleChange(event.target.value);
                  }}
                  className="h-10 rounded-xl bg-white px-3.5 text-base sm:flex-1"
                />
                <div className="flex items-center gap-2">
                  <form.Subscribe selector={(state) => state.isSubmitting}>
                    {(isSubmitting) => {
                      const busy = isSubmitting || renameMutation.isPending;
                      return (
                        <Button
                          type="submit"
                          size="sm"
                          className="h-10 rounded-xl px-4"
                          disabled={busy}
                        >
                          {busy ? 'Saving…' : 'Save'}
                        </Button>
                      );
                    }}
                  </form.Subscribe>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    className="h-10 rounded-xl px-4"
                    disabled={renameMutation.isPending}
                    onClick={onCancel}
                  >
                    Cancel
                  </Button>
                </div>
              </div>
              {hasError ? (
                <p id={`rename-tag-${tag.id}-error`} className="text-sm text-destructive" role="alert">
                  {fieldError}
                </p>
              ) : null}
            </div>
          );
        }}
      </form.Field>

      <form.Subscribe selector={(state) => state.errorMap.onSubmit}>
        {(formError) => {
          const message = errorMessage(formError);
          return message ? (
            <Alert variant="destructive" className="rounded-xl border-destructive/25 bg-destructive/5">
              <AlertDescription className="text-destructive">{message}</AlertDescription>
            </Alert>
          ) : null;
        }}
      </form.Subscribe>
    </form>
  );
}
