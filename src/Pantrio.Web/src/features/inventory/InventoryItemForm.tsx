import { useId, useState } from 'react';
import { useForm } from '@tanstack/react-form';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createIngredient, ingredientsQueryKey, type Ingredient } from '@/api/ingredients';
import {
  expirationKinds,
  supportedUnits,
  type ExpirationKind,
  type InventoryItemInput,
  type SupportedUnit,
} from '@/api/inventory';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { describeIngredientError, validateIngredientName } from '@/features/ingredients/ingredientValidation';
import { expirationKindLabel } from './inventoryDisplay';
import {
  describeInventoryError,
  errorMessage,
  firstErrorMessage,
  validateExpirationDate,
  validateExpirationKind,
  validateIngredientId,
  validateQuantity,
  validateUnit,
} from './inventoryValidation';

export interface InventoryFormValues {
  ingredientId: string;
  quantity: string;
  unit: SupportedUnit;
  expirationDate: string;
  expirationKind: '' | ExpirationKind;
}

interface InventoryItemFormProps {
  formLabel: string;
  initialValues?: Partial<InventoryFormValues>;
  ingredients: ReadonlyArray<Ingredient>;
  submitLabel: string;
  busySubmitLabel: string;
  onSubmit: (input: InventoryItemInput) => Promise<void>;
  onSuccess?: () => void;
  onCancel?: () => void;
}

const selectClassName =
  'h-11 w-full rounded-xl border border-input bg-white px-3.5 text-base outline-none transition-colors focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:bg-input/50 disabled:opacity-50 aria-invalid:border-destructive';

export function InventoryItemForm({
  formLabel,
  initialValues,
  ingredients,
  submitLabel,
  busySubmitLabel,
  onSubmit,
  onSuccess,
  onCancel,
}: InventoryItemFormProps) {
  const baseId = useId();
  const queryClient = useQueryClient();
  const [creatingIngredient, setCreatingIngredient] = useState(false);
  const [newIngredientName, setNewIngredientName] = useState('');
  const [newIngredientError, setNewIngredientError] = useState<string | null>(null);
  const [creatingIngredientBusy, setCreatingIngredientBusy] = useState(false);

  const defaultValues: InventoryFormValues = {
    ingredientId: initialValues?.ingredientId ?? '',
    quantity: initialValues?.quantity ?? '',
    unit: initialValues?.unit ?? 'g',
    expirationDate: initialValues?.expirationDate ?? '',
    expirationKind:
      initialValues?.expirationKind ?? (initialValues?.expirationDate ? 'unknown' : ''),
  };

  const createIngredientMutation = useMutation({ mutationFn: createIngredient });

  const form = useForm({
    defaultValues,
    listeners: {
      onChange: ({ formApi }) => {
        formApi.setErrorMap({ onSubmit: { fields: {} } });
      },
    },
    onSubmit: async ({ value, formApi }) => {
      const expirationDate = value.expirationDate.trim();
      const input: InventoryItemInput = {
        ingredientId: value.ingredientId,
        quantity: value.quantity.trim(),
        unit: value.unit,
        ...(expirationDate
          ? { expirationDate, expirationKind: value.expirationKind as ExpirationKind }
          : {}),
      };

      try {
        await onSubmit(input);
        formApi.reset();
        onSuccess?.();
      } catch (error) {
        const onSubmitError = describeInventoryError({ error });
        if (onSubmitError.kind === 'fields') {
          formApi.setErrorMap({ onSubmit: { fields: onSubmitError.fields } });
        } else {
          formApi.setErrorMap({ onSubmit: { form: onSubmitError.message, fields: {} } });
        }
      }
    },
  });

  const activeIngredients = ingredients
    .filter((ingredient) => !ingredient.archived)
    .sort((left, right) =>
      left.name.localeCompare(right.name, undefined, { sensitivity: 'base' }),
    );
  const initialIngredient = ingredients.find((ingredient) => ingredient.id === defaultValues.ingredientId);
  const archivedInitialIngredient = initialIngredient?.archived ? initialIngredient : undefined;

  async function handleCreateIngredient() {
    const name = newIngredientName.trim();
    const nameError = validateIngredientName(name);
    if (nameError) {
      setNewIngredientError(nameError);
      return;
    }

    setNewIngredientError(null);
    setCreatingIngredientBusy(true);

    try {
      const created = await createIngredientMutation.mutateAsync({ name });
      queryClient.setQueryData<Ingredient[]>(ingredientsQueryKey, (current) => {
        if (!current) {
          return [created];
        }
        if (current.some((ingredient) => ingredient.id === created.id)) {
          return current;
        }
        return [...current, created];
      });

      form.setFieldValue('ingredientId', created.id);
      setNewIngredientName('');
      setCreatingIngredient(false);
    } catch (error) {
      setNewIngredientError(describeIngredientError({ error }).message);
    } finally {
      setCreatingIngredientBusy(false);
    }
  }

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
      <div className="grid gap-4 sm:grid-cols-2">
        <form.Field
          name="ingredientId"
          validators={{
            onChange: ({ value }) => validateIngredientId(value),
            onSubmit: ({ value }) => validateIngredientId(value),
          }}
        >
          {(field) => {
            const fieldError = firstErrorMessage(field.state.meta.errors);
            const hasError = Boolean(fieldError);
            const ingredientId = `${baseId}-ingredient`;
            const ingredientErrorId = `${ingredientId}-error`;
            return (
              <div className="grid gap-2 sm:col-span-2">
                <Label htmlFor={ingredientId} className="text-sm font-semibold">
                  Ingredient
                </Label>
                <div className="flex flex-col gap-2 sm:flex-row">
                  <select
                    id={ingredientId}
                    name={field.name}
                    value={field.state.value}
                    aria-invalid={hasError || undefined}
                    aria-describedby={hasError ? ingredientErrorId : undefined}
                    onBlur={field.handleBlur}
                    onChange={(event) => {
                      field.handleChange(event.target.value);
                    }}
                    className={`${selectClassName} sm:flex-1`}
                  >
                    <option value="">Select an ingredient</option>
                    {archivedInitialIngredient ? (
                      <option value={archivedInitialIngredient.id} disabled>
                        {archivedInitialIngredient.name} (archived)
                      </option>
                    ) : null}
                    {activeIngredients.map((ingredient) => (
                      <option key={ingredient.id} value={ingredient.id}>
                        {ingredient.name}
                      </option>
                    ))}
                  </select>
                  <Button
                    type="button"
                    variant="outline"
                    className="h-11 rounded-xl px-4"
                    onClick={() => {
                      setNewIngredientError(null);
                      setCreatingIngredient((current) => !current);
                    }}
                  >
                    {creatingIngredient ? 'Cancel new ingredient' : 'Create new ingredient'}
                  </Button>
                </div>
                {hasError ? (
                  <p id={ingredientErrorId} className="text-sm text-destructive" role="alert">
                    {fieldError}
                  </p>
                ) : null}
                {creatingIngredient ? (
                  <div className="grid gap-3 rounded-2xl border border-border bg-muted/40 p-4">
                    <div className="grid gap-2">
                      <Label htmlFor={`${ingredientId}-new`} className="text-sm font-semibold">
                        New ingredient name
                      </Label>
                      <div className="flex flex-col gap-2 sm:flex-row">
                        <Input
                          id={`${ingredientId}-new`}
                          value={newIngredientName}
                          placeholder="e.g. Tomato"
                          aria-invalid={Boolean(newIngredientError) || undefined}
                          onChange={(event) => {
                            setNewIngredientName(event.target.value);
                            setNewIngredientError(null);
                          }}
                          onKeyDown={(event) => {
                            if (event.key === 'Enter') {
                              event.preventDefault();
                              void handleCreateIngredient();
                            }
                          }}
                          className="h-10 rounded-xl bg-white px-3.5 text-base sm:flex-1"
                        />
                        <Button
                          type="button"
                          variant="outline"
                          className="h-10 rounded-xl px-4"
                          disabled={creatingIngredientBusy}
                          onClick={() => {
                            void handleCreateIngredient();
                          }}
                        >
                          {creatingIngredientBusy ? 'Creating…' : 'Create ingredient'}
                        </Button>
                      </div>
                    </div>
                    {newIngredientError ? (
                      <p className="text-sm text-destructive" role="alert">
                        {newIngredientError}
                      </p>
                    ) : null}
                  </div>
                ) : null}
              </div>
            );
          }}
        </form.Field>

        <form.Field
          name="quantity"
          validators={{
            onChange: ({ value }) => validateQuantity(value),
            onSubmit: ({ value }) => validateQuantity(value),
          }}
        >
          {(field) => {
            const fieldError = firstErrorMessage(field.state.meta.errors);
            const hasError = Boolean(fieldError);
            const inputId = `${baseId}-quantity`;
            return (
              <div className="grid gap-2">
                <Label htmlFor={inputId} className="text-sm font-semibold">
                  Quantity
                </Label>
                <Input
                  id={inputId}
                  name={field.name}
                  inputMode="decimal"
                  placeholder="e.g. 500"
                  value={field.state.value}
                  aria-invalid={hasError || undefined}
                  aria-describedby={hasError ? `${inputId}-error` : undefined}
                  onBlur={field.handleBlur}
                  onChange={(event) => {
                    field.handleChange(event.target.value);
                  }}
                  className="h-11 rounded-xl bg-white px-3.5 text-base"
                />
                {hasError ? (
                  <p id={`${inputId}-error`} className="text-sm text-destructive" role="alert">
                    {fieldError}
                  </p>
                ) : null}
              </div>
            );
          }}
        </form.Field>

        <form.Field
          name="unit"
          validators={{
            onChange: ({ value }) => validateUnit(value),
            onSubmit: ({ value }) => validateUnit(value),
          }}
        >
          {(field) => {
            const fieldError = firstErrorMessage(field.state.meta.errors);
            const hasError = Boolean(fieldError);
            const inputId = `${baseId}-unit`;
            return (
              <div className="grid gap-2">
                <Label htmlFor={inputId} className="text-sm font-semibold">
                  Unit
                </Label>
                <select
                  id={inputId}
                  name={field.name}
                  value={field.state.value}
                  aria-invalid={hasError || undefined}
                  aria-describedby={hasError ? `${inputId}-error` : undefined}
                  onBlur={field.handleBlur}
                  onChange={(event) => {
                    field.handleChange(event.target.value as SupportedUnit);
                  }}
                  className={selectClassName}
                >
                  {supportedUnits.map((unit) => (
                    <option key={unit} value={unit}>
                      {unit}
                    </option>
                  ))}
                </select>
                {hasError ? (
                  <p id={`${inputId}-error`} className="text-sm text-destructive" role="alert">
                    {fieldError}
                  </p>
                ) : null}
              </div>
            );
          }}
        </form.Field>

        <form.Field
          name="expirationDate"
          validators={{
            onChange: ({ value }) => validateExpirationDate(value),
            onSubmit: ({ value }) => validateExpirationDate(value),
          }}
        >
          {(field) => {
            const fieldError = firstErrorMessage(field.state.meta.errors);
            const hasError = Boolean(fieldError);
            const inputId = `${baseId}-expiration-date`;
            return (
              <div className="grid gap-2">
                <Label htmlFor={inputId} className="text-sm font-semibold">
                  Expiration date
                </Label>
                <Input
                  id={inputId}
                  name={field.name}
                  type="date"
                  value={field.state.value}
                  aria-invalid={hasError || undefined}
                  aria-describedby={hasError ? `${inputId}-error` : undefined}
                  onBlur={field.handleBlur}
                  onChange={(event) => {
                    const nextDate = event.target.value;
                    field.handleChange(nextDate);
                    const currentKind = form.getFieldValue('expirationKind');
                    const nextKind: '' | ExpirationKind =
                      nextDate === '' ? '' : currentKind === '' ? 'unknown' : currentKind;
                    form.setFieldValue('expirationKind', nextKind);
                  }}
                  className="h-11 rounded-xl bg-white px-3.5 text-base"
                />
                {hasError ? (
                  <p id={`${inputId}-error`} className="text-sm text-destructive" role="alert">
                    {fieldError}
                  </p>
                ) : null}
              </div>
            );
          }}
        </form.Field>

        <form.Field
          name="expirationKind"
          validators={{
            onChange: ({ value }) =>
              validateExpirationKind({
                expirationDate: form.getFieldValue('expirationDate'),
                expirationKind: value,
              }),
            onSubmit: ({ value }) =>
              validateExpirationKind({
                expirationDate: form.getFieldValue('expirationDate'),
                expirationKind: value,
              }),
          }}
        >
          {(field) => {
            const fieldError = firstErrorMessage(field.state.meta.errors);
            const hasError = Boolean(fieldError);
            const inputId = `${baseId}-expiration-kind`;
            return (
              <form.Subscribe selector={(state) => state.values.expirationDate}>
                {(expirationDate) => {
                  const hasDate = expirationDate.trim() !== '';
                  return (
                    <div className="grid gap-2">
                      <Label htmlFor={inputId} className="text-sm font-semibold">
                        Expiration kind
                      </Label>
                      <select
                        id={inputId}
                        name={field.name}
                        value={field.state.value}
                        disabled={!hasDate}
                        aria-invalid={hasError || undefined}
                        aria-describedby={hasError ? `${inputId}-error` : undefined}
                        onBlur={field.handleBlur}
                        onChange={(event) => {
                          field.handleChange(event.target.value as '' | ExpirationKind);
                        }}
                        className={selectClassName}
                      >
                        {hasDate ? (
                          expirationKinds.map((kind) => (
                            <option key={kind} value={kind}>
                              {expirationKindLabel(kind)}
                            </option>
                          ))
                        ) : (
                          <option value="">No expiration date</option>
                        )}
                      </select>
                      {hasError ? (
                        <p id={`${inputId}-error`} className="text-sm text-destructive" role="alert">
                          {fieldError}
                        </p>
                      ) : null}
                    </div>
                  );
                }}
              </form.Subscribe>
            );
          }}
        </form.Field>
      </div>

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
