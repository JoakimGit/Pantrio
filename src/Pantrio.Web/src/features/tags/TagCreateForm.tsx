import { useForm } from '@tanstack/react-form';
import { useMutation } from '@tanstack/react-query';
import { createTag, type Tag } from '@/api/tags';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { describeTagError, errorMessage, firstErrorMessage, validateTagName } from './tagValidation';

interface TagCreateFormProps {
  tags: ReadonlyArray<Tag>;
}

export function TagCreateForm({ tags }: TagCreateFormProps) {
  const createMutation = useMutation({
    mutationFn: createTag,
  });

  const form = useForm({
    defaultValues: { name: '' },
    listeners: {
      onChange: ({ formApi }) => {
        formApi.setErrorMap({ onSubmit: { fields: {} } });
      },
    },
    onSubmit: async ({ value, formApi }) => {
      try {
        await createMutation.mutateAsync({ name: value.name.trim() });
        formApi.reset();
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
      aria-label="Create tag"
      className="grid gap-4"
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
              <Label htmlFor="new-tag-name" className="text-sm font-semibold">
                New tag name
              </Label>
              <div className="flex flex-col gap-2 sm:flex-row">
                <Input
                  id="new-tag-name"
                  name={field.name}
                  placeholder="e.g. Dinner"
                  value={field.state.value}
                  aria-invalid={hasError || undefined}
                  aria-describedby={hasError ? 'new-tag-name-error' : undefined}
                  onBlur={field.handleBlur}
                  onChange={(event) => {
                    field.handleChange(event.target.value);
                  }}
                  className="h-11 rounded-xl bg-white px-3.5 text-base sm:flex-1"
                />
                <form.Subscribe selector={(state) => state.isSubmitting}>
                  {(isSubmitting) => {
                    const busy = isSubmitting || createMutation.isPending;
                    return (
                      <Button
                        type="submit"
                        size="lg"
                        className="h-11 rounded-xl px-5 text-base font-semibold"
                        disabled={busy}
                      >
                        {busy ? 'Adding…' : 'Add tag'}
                      </Button>
                    );
                  }}
                </form.Subscribe>
              </div>
              {hasError ? (
                <p id="new-tag-name-error" className="text-sm text-destructive" role="alert">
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
