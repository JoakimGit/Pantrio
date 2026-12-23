import { useId } from 'react';
import { useForm } from '@tanstack/react-form';
import type { Ingredient } from '@/api/ingredients';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { describeIngredientError, errorMessage, firstErrorMessage, validateIngredientName } from './ingredientValidation';

interface IngredientNameFormProps {
  formLabel: string;
  nameLabel: string;
  namePlaceholder?: string;
  initialName: string;
  submitLabel: string;
  busySubmitLabel: string;
  ingredients: ReadonlyArray<Ingredient>;
  onSubmit: (name: string) => Promise<void>;
  onSuccess?: () => void;
  onCancel?: () => void;
}

export function IngredientNameForm({
  formLabel,
  nameLabel,
  namePlaceholder,
  initialName,
  submitLabel,
  busySubmitLabel,
  ingredients,
  onSubmit,
  onSuccess,
  onCancel,
}: IngredientNameFormProps) {
  const baseId = useId();
  const nameId = `${baseId}-name`;
  const nameErrorId = `${nameId}-error`;

  const form = useForm({
    defaultValues: { name: initialName },
    listeners: {
      onChange: ({ formApi }) => {
        formApi.setErrorMap({ onSubmit: { fields: {} } });
      },
    },
    onSubmit: async ({ value, formApi }) => {
      try {
        await onSubmit(value.name.trim());
        formApi.reset();
        onSuccess?.();
      } catch (error) {
        const onSubmitError = describeIngredientError({ error });
        formApi.setErrorMap({
          onSubmit:
            onSubmitError.kind === 'field'
              ? { fields: { name: onSubmitError.message } }
              : { form: onSubmitError.message, fields: {} },
        });
      }
    },
  });

  return (
    <form
      aria-label={formLabel}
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
          onChange: ({ value }) => validateIngredientName(value),
          onSubmit: ({ value }) => validateIngredientName(value),
        }}
      >
        {(field) => {
          const fieldError = firstErrorMessage(field.state.meta.errors);
          const hasError = Boolean(fieldError);
          return (
            <div className="grid gap-2">
              <Label htmlFor={nameId} className="text-sm font-semibold">
                {nameLabel}
              </Label>
              <Input
                id={nameId}
                name={field.name}
                placeholder={namePlaceholder}
                value={field.state.value}
                aria-invalid={hasError || undefined}
                aria-describedby={hasError ? nameErrorId : undefined}
                onBlur={field.handleBlur}
                onChange={(event) => {
                  field.handleChange(event.target.value);
                }}
                className="h-11 rounded-xl bg-white px-3.5 text-base"
              />
              {hasError ? (
                <p id={nameErrorId} className="text-sm text-destructive" role="alert">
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

      <div className="flex flex-wrap items-center gap-2">
        <form.Subscribe selector={(state) => state.isSubmitting}>
          {(isSubmitting) => (
            <>
              <Button
                type="submit"
                size="lg"
                className="h-11 rounded-xl px-5 text-base font-semibold"
                disabled={isSubmitting}
              >
                {isSubmitting ? busySubmitLabel : submitLabel}
              </Button>
              {onCancel ? (
                <Button
                  type="button"
                  variant="outline"
                  size="lg"
                  className="h-11 rounded-xl px-5"
                  disabled={isSubmitting}
                  onClick={onCancel}
                >
                  Cancel
                </Button>
              ) : null}
            </>
          )}
        </form.Subscribe>
      </div>
    </form>
  );
}
