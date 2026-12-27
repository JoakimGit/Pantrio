import { useId, useState, type FormEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ArrowDownIcon, ArrowUpIcon, PlusIcon } from 'lucide-react';
import { createIngredient, ingredientsQueryKey, type Ingredient } from '@/api/ingredients';
import { supportedUnits, type SupportedUnit } from '@/api/inventory';
import { createTag, tagsQueryKey, type Tag } from '@/api/tags';
import type { Recipe, RecipeInput, RecipeMediaInput } from '@/api/recipes';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { describeIngredientError, validateIngredientName } from '@/features/ingredients/ingredientValidation';
import { describeTagError, validateTagName } from '@/features/tags/tagValidation';
import { RecipePhotoField } from './RecipePhotoField';
import {
  describeRecipeError,
  newEmptyLine,
  newIngredientLine,
  newStep,
  toRecipeInput,
  toRecipeMedia,
  validateRecipeForm,
  type RecipeFormValues,
  type RecipeIngredientLineValues,
  type RecipePhotoValues,
  type RecipeStepValues,
} from './recipeValidation';

interface RecipeFormProps {
  formLabel: string;
  initialValues: RecipeFormValues;
  ingredients: ReadonlyArray<Ingredient>;
  tags: ReadonlyArray<Tag>;
  submitLabel: string;
  busySubmitLabel: string;
  isUpdate?: boolean;
  onSubmit: (input: RecipeInput, media: RecipeMediaInput) => Promise<Recipe>;
  onSuccess?: (recipe: Recipe) => void;
  onCancel?: () => void;
}

const selectClassName =
  'h-11 w-full rounded-xl border border-input bg-white px-3.5 text-base outline-none transition-colors focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive';

const textareaClassName =
  'min-h-24 w-full rounded-xl border border-input bg-white px-3.5 py-2.5 text-base outline-none transition-colors focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive';

const ingredientLineGridClassName =
  'lg:grid-cols-[minmax(0,1.5fr)_minmax(0,0.6fr)_minmax(0,0.6fr)_minmax(0,1fr)_12rem]';

function FieldError({ id, message }: { id?: string; message?: string }) {
  if (!message) {
    return null;
  }
  return (
    <p id={id} className="text-sm text-destructive" role="alert">
      {message}
    </p>
  );
}

export function RecipeForm({
  formLabel,
  initialValues,
  ingredients,
  tags,
  submitLabel,
  busySubmitLabel,
  isUpdate = false,
  onSubmit,
  onSuccess,
  onCancel,
}: RecipeFormProps) {
  const baseId = useId();
  const queryClient = useQueryClient();
  const [values, setValues] = useState(initialValues);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const [ingredientCreatorOpen, setIngredientCreatorOpen] = useState(false);
  const [newIngredientName, setNewIngredientName] = useState('');
  const [newIngredientError, setNewIngredientError] = useState<string | null>(null);
  const [creatingIngredient, setCreatingIngredient] = useState(false);

  const [newTagName, setNewTagName] = useState('');
  const [newTagError, setNewTagError] = useState<string | null>(null);
  const [creatingTag, setCreatingTag] = useState(false);

  const createIngredientMutation = useMutation({ mutationFn: createIngredient });
  const createTagMutation = useMutation({ mutationFn: createTag });

  const activeIngredients = ingredients
    .filter((ingredient) => !ingredient.archived)
    .sort((left, right) =>
      left.name.localeCompare(right.name, undefined, { sensitivity: 'base' }),
    );
  const sortedTags = [...tags].sort((left, right) =>
    left.name.localeCompare(right.name, undefined, { sensitivity: 'base' }),
  );

  function clearErrors() {
    setErrors({});
    setFormError(null);
  }

  function clearFieldError(key: string) {
    setErrors((previous) => {
      if (!(key in previous)) {
        return previous;
      }
      const next = { ...previous };
      delete next[key];
      return next;
    });
    setFormError(null);
  }

  function updateField<Field extends keyof RecipeFormValues>(
    field: Field,
    value: RecipeFormValues[Field],
    errorKey: string = field,
  ) {
    setValues((previous) => ({ ...previous, [field]: value }));
    clearFieldError(errorKey);
  }

  function clearIndexedFieldErrors({
    collection,
    index,
    fields,
    clearCollectionError = false,
  }: {
    collection: 'ingredients' | 'steps';
    index: number;
    fields: ReadonlyArray<string>;
    clearCollectionError?: boolean;
  }) {
    setErrors((previous) => {
      const next = { ...previous };
      let changed = false;
      for (const field of fields) {
        const key = `${collection}[${index}].${field}`;
        if (key in next) {
          delete next[key];
          changed = true;
        }
      }
      if (clearCollectionError && collection in next) {
        delete next[collection];
        changed = true;
      }
      return changed ? next : previous;
    });
    setFormError(null);
  }

  function updateIngredientLine(index: number, patch: Partial<RecipeIngredientLineValues>) {
    setValues((previous) => ({
      ...previous,
      ingredients: previous.ingredients.map((line, lineIndex) =>
        lineIndex === index ? { ...line, ...patch } : line,
      ),
    }));
    clearIndexedFieldErrors({
      collection: 'ingredients',
      index,
      fields: Object.keys(patch),
      clearCollectionError: 'ingredientId' in patch,
    });
  }

  function addIngredientLine() {
    setValues((previous) => ({
      ...previous,
      ingredients: [...previous.ingredients, newIngredientLine()],
    }));
    clearErrors();
  }

  function addEmptyLine() {
    setValues((previous) => ({
      ...previous,
      ingredients: [...previous.ingredients, newEmptyLine()],
    }));
    clearErrors();
  }

  function removeIngredientLine(index: number) {
    setValues((previous) => ({
      ...previous,
      ingredients: previous.ingredients.filter((_, lineIndex) => lineIndex !== index),
    }));
    clearErrors();
  }

  function moveIngredientLine(index: number, delta: number) {
    const target = index + delta;
    if (target < 0 || target >= values.ingredients.length) {
      return;
    }
    setValues((previous) => {
      const ingredients = [...previous.ingredients];
      const [moved] = ingredients.splice(index, 1);
      if (moved) {
        ingredients.splice(target, 0, moved);
      }
      return { ...previous, ingredients };
    });
    clearErrors();
  }

  function updateStep(index: number, patch: Partial<RecipeStepValues>) {
    setValues((previous) => ({
      ...previous,
      steps: previous.steps.map((step, stepIndex) =>
        stepIndex === index ? { ...step, ...patch } : step,
      ),
    }));
    clearIndexedFieldErrors({
      collection: 'steps',
      index,
      fields: Object.keys(patch).map((field) => (field === 'photo' ? 'photoId' : field)),
    });
    if ('photo' in patch) {
      clearFieldError(`stepPhoto_${index}`);
    }
  }

  function updateCoverPhoto(photo: RecipePhotoValues) {
    setValues((previous) => ({ ...previous, coverPhoto: photo }));
    clearFieldError('coverPhoto');
    clearFieldError('coverPhotoId');
  }

  function addStep() {
    setValues((previous) => ({ ...previous, steps: [...previous.steps, newStep()] }));
    clearErrors();
  }

  function removeStep(index: number) {
    setValues((previous) => ({
      ...previous,
      steps: previous.steps.filter((_, stepIndex) => stepIndex !== index),
    }));
    clearErrors();
  }

  function moveStep(index: number, delta: number) {
    const target = index + delta;
    if (target < 0 || target >= values.steps.length) {
      return;
    }
    setValues((previous) => {
      const steps = [...previous.steps];
      const [moved] = steps.splice(index, 1);
      if (moved) {
        steps.splice(target, 0, moved);
      }
      return { ...previous, steps };
    });
    clearErrors();
  }

  function toggleTag(tagId: string, checked: boolean) {
    setValues((previous) => ({
      ...previous,
      tagIds: checked
        ? previous.tagIds.includes(tagId)
          ? previous.tagIds
          : [...previous.tagIds, tagId]
        : previous.tagIds.filter((id) => id !== tagId),
    }));
    clearFieldError('tagIds');
  }

  function resetIngredientCreator() {
    setIngredientCreatorOpen(false);
    setNewIngredientName('');
    setNewIngredientError(null);
  }

  async function handleCreateIngredient() {
    const name = newIngredientName.trim();
    const nameError = validateIngredientName(name);
    if (nameError) {
      setNewIngredientError(nameError);
      return;
    }

    setNewIngredientError(null);
    setCreatingIngredient(true);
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
      const targetIndex = values.ingredients.findIndex(
        (line) => line.kind === 'ingredient' && line.ingredientId === '',
      );
      if (targetIndex >= 0) {
        setValues((previous) => ({
          ...previous,
          ingredients: previous.ingredients.map((line, lineIndex) =>
            lineIndex === targetIndex ? { ...line, ingredientId: created.id } : line,
          ),
        }));
        clearIndexedFieldErrors({
          collection: 'ingredients',
          index: targetIndex,
          fields: ['ingredientId'],
          clearCollectionError: true,
        });
      } else {
        setValues((previous) => ({
          ...previous,
          ingredients: [
            ...previous.ingredients,
            { ...newIngredientLine(), ingredientId: created.id },
          ],
        }));
      }
      resetIngredientCreator();
    } catch (error) {
      setNewIngredientError(describeIngredientError({ error }).message);
    } finally {
      setCreatingIngredient(false);
    }
  }

  async function handleCreateTag() {
    const name = newTagName.trim();
    const nameError = validateTagName(name);
    if (nameError) {
      setNewTagError(nameError);
      return;
    }

    setNewTagError(null);
    setCreatingTag(true);
    try {
      const created = await createTagMutation.mutateAsync({ name });
      queryClient.setQueryData<Tag[]>(tagsQueryKey, (current) => {
        if (!current) {
          return [created];
        }
        if (current.some((tag) => tag.id === created.id)) {
          return current;
        }
        return [...current, created];
      });
      setValues((previous) => ({
        ...previous,
        tagIds: previous.tagIds.includes(created.id)
          ? previous.tagIds
          : [...previous.tagIds, created.id],
      }));
      clearFieldError('tagIds');
      setNewTagName('');
    } catch (error) {
      setNewTagError(describeTagError({ error, tags }).message);
    } finally {
      setCreatingTag(false);
    }
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const validationErrors = validateRecipeForm(values);
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors);
      setFormError(null);
      return;
    }

    setErrors({});
    setFormError(null);
    setIsSubmitting(true);
    try {
      const recipe = await onSubmit(toRecipeInput(values, isUpdate), toRecipeMedia(values));
      onSuccess?.(recipe);
    } catch (error) {
      const uploadedStepIndex = values.steps.findIndex((step) => Boolean(step.photo.file));
      const fallbackPhotoField = values.coverPhoto.file
        ? 'coverPhoto'
        : uploadedStepIndex >= 0
          ? `stepPhoto_${uploadedStepIndex}`
          : undefined;
      const described = describeRecipeError(error, fallbackPhotoField);
      setErrors(described.fields);
      setFormError(described.form ?? null);
    } finally {
      setIsSubmitting(false);
    }
  }

  const ingredientLineLabels = values.ingredients
    .reduce<{ labels: string[]; ingredientCount: number; emptyCount: number }>(
      (state, line) => {
        if (line.kind === 'empty') {
          const emptyCount = state.emptyCount + 1;
          return {
            ...state,
            labels: [...state.labels, `Empty line ${emptyCount}`],
            emptyCount,
          };
        }
        const ingredientCount = state.ingredientCount + 1;
        return {
          ...state,
          labels: [...state.labels, `Ingredient line ${ingredientCount}`],
          ingredientCount,
        };
      },
      { labels: [], ingredientCount: 0, emptyCount: 0 },
    )
    .labels;

  return (
    <form aria-label={formLabel} className="grid gap-6" noValidate onSubmit={handleSubmit}>
      <div className="grid gap-2">
        <Label htmlFor={`${baseId}-title`} className="text-sm font-semibold">
          Title
        </Label>
        <Input
          id={`${baseId}-title`}
          value={values.title}
          placeholder="e.g. Tomato soup"
          aria-invalid={Boolean(errors.title) || undefined}
          aria-describedby={errors.title ? `${baseId}-title-error` : undefined}
          onChange={(event) => {
            updateField('title', event.target.value);
          }}
          className="h-11 rounded-xl bg-white px-3.5 text-base"
        />
        <FieldError id={`${baseId}-title-error`} message={errors.title} />
      </div>

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="grid gap-2">
          <Label htmlFor={`${baseId}-rating`} className="text-sm font-semibold">
            Rating
          </Label>
          <select
            id={`${baseId}-rating`}
            value={values.rating}
            aria-invalid={Boolean(errors.rating) || undefined}
            aria-describedby={errors.rating ? `${baseId}-rating-error` : undefined}
            onChange={(event) => {
              updateField('rating', event.target.value);
            }}
            className={selectClassName}
          >
            <option value="">Not rated</option>
            {[1, 2, 3, 4, 5].map((rating) => (
              <option key={rating} value={String(rating)}>
                {rating}
              </option>
            ))}
          </select>
          <FieldError id={`${baseId}-rating-error`} message={errors.rating} />
        </div>

        <div className="grid gap-2">
          <Label htmlFor={`${baseId}-prep-time`} className="text-sm font-semibold">
            Prep time (minutes)
          </Label>
          <Input
            id={`${baseId}-prep-time`}
            inputMode="numeric"
            value={values.prepTimeMinutes}
            aria-invalid={Boolean(errors.prepTimeMinutes) || undefined}
            aria-describedby={errors.prepTimeMinutes ? `${baseId}-prep-time-error` : undefined}
            onChange={(event) => {
              updateField('prepTimeMinutes', event.target.value);
            }}
            className="h-11 rounded-xl bg-white px-3.5 text-base"
          />
          <FieldError id={`${baseId}-prep-time-error`} message={errors.prepTimeMinutes} />
        </div>

        <div className="grid gap-2">
          <Label htmlFor={`${baseId}-cook-time`} className="text-sm font-semibold">
            Cook time (minutes)
          </Label>
          <Input
            id={`${baseId}-cook-time`}
            inputMode="numeric"
            value={values.cookTimeMinutes}
            aria-invalid={Boolean(errors.cookTimeMinutes) || undefined}
            aria-describedby={errors.cookTimeMinutes ? `${baseId}-cook-time-error` : undefined}
            onChange={(event) => {
              updateField('cookTimeMinutes', event.target.value);
            }}
            className="h-11 rounded-xl bg-white px-3.5 text-base"
          />
          <FieldError id={`${baseId}-cook-time-error`} message={errors.cookTimeMinutes} />
        </div>

        <div className="grid gap-2">
          <Label htmlFor={`${baseId}-servings`} className="text-sm font-semibold">
            Servings
          </Label>
          <Input
            id={`${baseId}-servings`}
            inputMode="numeric"
            value={values.servings}
            aria-invalid={Boolean(errors.servings) || undefined}
            aria-describedby={errors.servings ? `${baseId}-servings-error` : undefined}
            onChange={(event) => {
              updateField('servings', event.target.value);
            }}
            className="h-11 rounded-xl bg-white px-3.5 text-base"
          />
          <FieldError id={`${baseId}-servings-error`} message={errors.servings} />
        </div>
      </div>

      <div className="grid gap-2">
        <Label htmlFor={`${baseId}-notes`} className="text-sm font-semibold">
          Notes
        </Label>
        <textarea
          id={`${baseId}-notes`}
          value={values.notes}
          rows={4}
          aria-invalid={Boolean(errors.notes) || undefined}
          aria-describedby={errors.notes ? `${baseId}-notes-error` : undefined}
          onChange={(event) => {
            updateField('notes', event.target.value);
          }}
          className={textareaClassName}
        />
        <FieldError id={`${baseId}-notes-error`} message={errors.notes} />
      </div>

      <section aria-labelledby={`${baseId}-cover-photo-heading`} className="grid gap-3">
        <h2 id={`${baseId}-cover-photo-heading`} className="font-heading text-xl font-semibold">
          Cover image
        </h2>
        <RecipePhotoField
          id={`${baseId}-cover-photo`}
          label="Cover photo"
          previewAlt="Cover photo preview"
          removeLabel="Remove cover photo"
          photo={values.coverPhoto}
          error={errors.coverPhoto ?? errors.coverPhotoId}
          onChange={updateCoverPhoto}
        />
      </section>

      <section aria-labelledby={`${baseId}-tags-heading`} className="grid gap-3">
        <h2 id={`${baseId}-tags-heading`} className="font-heading text-xl font-semibold">
          Tags
        </h2>
        {sortedTags.length === 0 ? (
          <p className="text-sm text-muted-foreground">
            No tags yet. Create one below to organize this recipe.
          </p>
        ) : (
          <fieldset aria-label="Tags" className="flex flex-wrap gap-2">
            {sortedTags.map((tag) => (
              <label
                key={tag.id}
                className="inline-flex cursor-pointer items-center gap-2 rounded-full border border-border bg-white px-3 py-1.5 text-sm text-foreground"
              >
                <input
                  type="checkbox"
                  checked={values.tagIds.includes(tag.id)}
                  onChange={(event) => {
                    toggleTag(tag.id, event.target.checked);
                  }}
                  className="size-4 rounded border-input"
                />
                {tag.name}
              </label>
            ))}
          </fieldset>
        )}
        <FieldError message={errors.tagIds} />
        <div className="grid gap-2 rounded-2xl border border-border bg-muted/40 p-4">
          <Label htmlFor={`${baseId}-new-tag`} className="text-sm font-semibold">
            New tag name
          </Label>
          <div className="flex flex-col gap-2 sm:flex-row">
            <Input
              id={`${baseId}-new-tag`}
              value={newTagName}
              placeholder="e.g. Dinner"
              aria-invalid={Boolean(newTagError) || undefined}
              onChange={(event) => {
                setNewTagName(event.target.value);
                setNewTagError(null);
              }}
              onKeyDown={(event) => {
                if (event.key === 'Enter') {
                  event.preventDefault();
                  void handleCreateTag();
                }
              }}
              className="h-10 rounded-xl bg-white px-3.5 text-base sm:flex-1"
            />
            <Button
              type="button"
              variant="outline"
              className="h-10 rounded-xl px-4"
              disabled={creatingTag}
              onClick={() => {
                void handleCreateTag();
              }}
            >
              {creatingTag ? 'Creating…' : 'Create tag'}
            </Button>
          </div>
          {newTagError ? (
            <p className="text-sm text-destructive" role="alert">
              {newTagError}
            </p>
          ) : null}
        </div>
      </section>

      <section aria-labelledby={`${baseId}-ingredients-heading`} className="grid gap-3">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 id={`${baseId}-ingredients-heading`} className="font-heading text-xl font-semibold">
            Ingredients
          </h2>
          <div className="flex flex-wrap items-center gap-2">
            <Button
              type="button"
              variant="outline"
              className="h-9 rounded-xl px-3"
              onClick={() => {
                if (ingredientCreatorOpen) {
                  resetIngredientCreator();
                } else {
                  setNewIngredientError(null);
                  setNewIngredientName('');
                  setIngredientCreatorOpen(true);
                }
              }}
            >
              {ingredientCreatorOpen ? 'Cancel new ingredient' : 'Create new ingredient'}
            </Button>
            <Button
              type="button"
              variant="outline"
              className="h-9 rounded-xl px-3"
              onClick={addEmptyLine}
            >
              Add empty line
            </Button>
            <Button
              type="button"
              variant="outline"
              className="h-9 rounded-xl px-3"
              onClick={addIngredientLine}
            >
              <PlusIcon />
              Add ingredient line
            </Button>
          </div>
        </div>
        <FieldError message={errors.ingredients} />
        {ingredientCreatorOpen ? (
          <div className="grid gap-3 rounded-2xl border border-border bg-muted/40 p-4">
            <div className="grid gap-2">
              <Label htmlFor={`${baseId}-new-ingredient`} className="text-sm font-semibold">
                New ingredient name
              </Label>
              <div className="flex flex-col gap-2 sm:flex-row">
                <Input
                  id={`${baseId}-new-ingredient`}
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
                  disabled={creatingIngredient}
                  onClick={() => {
                    void handleCreateIngredient();
                  }}
                >
                  {creatingIngredient ? 'Creating…' : 'Create ingredient'}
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
        <div
          aria-hidden="true"
          className={`hidden gap-2 px-2 text-xs font-semibold uppercase tracking-[0.08em] text-muted-foreground lg:grid ${ingredientLineGridClassName}`}
        >
          <span>Ingredient</span>
          <span>Quantity</span>
          <span>Unit</span>
          <span>Note</span>
          <span />
        </div>
        {values.ingredients.map((line, index) => {
          const lineLabel = ingredientLineLabels[index] ?? `Ingredient line ${index + 1}`;
          if (line.kind === 'empty') {
            return (
              <div
                key={line.key}
                role="group"
                aria-label={lineLabel}
                className="px-2 py-2"
              >
                <div className="flex items-center justify-between gap-3 rounded-2xl bg-muted/25 border border-dashed border-border px-4 py-2">
                  <span className="text-sm text-muted-foreground">Empty line</span>
                  <div className="flex items-center gap-1">
                    <Button
                      type="button"
                      variant="outline"
                      size="icon"
                      aria-label="Move up"
                      title="Move up"
                      className="size-8 rounded-lg"
                      disabled={index === 0}
                      onClick={() => {
                        moveIngredientLine(index, -1);
                      }}
                    >
                      <ArrowUpIcon />
                    </Button>
                    <Button
                      type="button"
                      variant="outline"
                      size="icon"
                      aria-label="Move down"
                      title="Move down"
                      className="size-8 rounded-lg"
                      disabled={index === values.ingredients.length - 1}
                      onClick={() => {
                        moveIngredientLine(index, 1);
                      }}
                    >
                      <ArrowDownIcon />
                    </Button>
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className="h-8 rounded-lg px-3"
                      onClick={() => {
                        removeIngredientLine(index);
                      }}
                    >
                      Remove
                    </Button>
                  </div>
                </div>
              </div>
            );
          }

          const prefix = `ingredients[${index}]`;
          const ingredientId = `${baseId}-ingredient-${line.key}`;
          const quantityId = `${baseId}-quantity-${line.key}`;
          const unitId = `${baseId}-unit-${line.key}`;
          const noteId = `${baseId}-note-${line.key}`;
          const selectedIngredient = ingredients.find((ingredient) => ingredient.id === line.ingredientId);
          const archivedSelected = selectedIngredient?.archived ? selectedIngredient : undefined;
          const ingredientError = errors[`${prefix}.ingredientId`];
          const quantityError = errors[`${prefix}.quantity`];
          const unitError = errors[`${prefix}.unit`];
          const noteError = errors[`${prefix}.note`];

          return (
            <fieldset
              key={line.key}
              aria-label={lineLabel}
              className="p-2"
            >
              <div className={`grid gap-2 lg:items-start ${ingredientLineGridClassName}`}>
                <div className="grid gap-1">
                  <Label htmlFor={ingredientId} className="text-sm font-semibold lg:sr-only">
                    Ingredient
                  </Label>
                  <select
                    id={ingredientId}
                    value={line.ingredientId}
                    aria-invalid={Boolean(ingredientError) || undefined}
                    aria-describedby={ingredientError ? `${ingredientId}-error` : undefined}
                    onChange={(event) => {
                      updateIngredientLine(index, { ingredientId: event.target.value });
                    }}
                    className={selectClassName}
                  >
                    <option value="">Select an ingredient</option>
                    {archivedSelected ? (
                      <option value={archivedSelected.id} disabled>
                        {archivedSelected.name} (archived)
                      </option>
                    ) : null}
                    {activeIngredients.map((ingredient) => (
                      <option key={ingredient.id} value={ingredient.id}>
                        {ingredient.name}
                      </option>
                    ))}
                  </select>
                  <FieldError id={`${ingredientId}-error`} message={ingredientError} />
                </div>
                <div className="grid gap-1">
                  <Label htmlFor={quantityId} className="text-sm font-semibold lg:sr-only">
                    Quantity
                  </Label>
                  <Input
                    id={quantityId}
                    inputMode="decimal"
                    placeholder="e.g. 500"
                    value={line.quantity}
                    aria-invalid={Boolean(quantityError) || undefined}
                    aria-describedby={quantityError ? `${quantityId}-error` : undefined}
                    onChange={(event) => {
                      updateIngredientLine(index, { quantity: event.target.value });
                    }}
                    className="h-11 rounded-xl bg-white px-3.5 text-base"
                  />
                  <FieldError id={`${quantityId}-error`} message={quantityError} />
                </div>
                <div className="grid gap-1">
                  <Label htmlFor={unitId} className="text-sm font-semibold lg:sr-only">
                    Unit
                  </Label>
                  <select
                    id={unitId}
                    value={line.unit}
                    aria-invalid={Boolean(unitError) || undefined}
                    aria-describedby={unitError ? `${unitId}-error` : undefined}
                    onChange={(event) => {
                      updateIngredientLine(index, { unit: event.target.value as SupportedUnit });
                    }}
                    className={selectClassName}
                  >
                    {supportedUnits.map((unit) => (
                      <option key={unit} value={unit}>
                        {unit}
                      </option>
                    ))}
                  </select>
                  <FieldError id={`${unitId}-error`} message={unitError} />
                </div>
                <div className="grid gap-1">
                  <Input
                    id={noteId}
                    aria-label="Note"
                    placeholder="Optional, e.g. Diced"
                    value={line.note}
                    aria-invalid={Boolean(noteError) || undefined}
                    aria-describedby={noteError ? `${noteId}-error` : undefined}
                    onChange={(event) => {
                      updateIngredientLine(index, { note: event.target.value });
                    }}
                    className="h-11 rounded-xl bg-white px-3.5 text-base"
                  />
                  <FieldError id={`${noteId}-error`} message={noteError} />
                </div>
                <div className="flex items-center gap-1">
                  <Button
                    type="button"
                    variant="outline"
                    size="icon"
                    aria-label="Move up"
                    title="Move up"
                    className="size-11 rounded-xl"
                    disabled={index === 0}
                    onClick={() => {
                      moveIngredientLine(index, -1);
                    }}
                  >
                    <ArrowUpIcon />
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    size="icon"
                    aria-label="Move down"
                    title="Move down"
                    className="size-11 rounded-xl"
                    disabled={index === values.ingredients.length - 1}
                    onClick={() => {
                      moveIngredientLine(index, 1);
                    }}
                  >
                    <ArrowDownIcon />
                  </Button>
                  <Button
                    type="button"
                    variant="destructive"
                    className="h-11 rounded-xl px-3"
                    onClick={() => {
                      removeIngredientLine(index);
                    }}
                  >
                    Remove
                  </Button>
                </div>
              </div>
            </fieldset>
          );
        })}
      </section>

      <section aria-labelledby={`${baseId}-steps-heading`} className="grid gap-3">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 id={`${baseId}-steps-heading`} className="font-heading text-xl font-semibold">
            Steps
          </h2>
          <Button type="button" variant="outline" className="h-9 rounded-xl px-3" onClick={addStep}>
            <PlusIcon />
            Add step
          </Button>
        </div>
        <FieldError message={errors.steps} />
        {values.steps.map((step, index) => {
          const instructionId = `${baseId}-instruction-${step.key}`;
          const instructionError = errors[`steps[${index}].instruction`];
          const stepIdError = errors[`steps[${index}].id`];
          return (
            <fieldset
              key={step.key}
              aria-label={`Step ${index + 1}`}
              className="grid gap-3 rounded-2xl"
            >
              <legend className="p-1 text-sm font-semibold text-foreground">
                Step {index + 1}
              </legend>
              <div className="grid gap-2">
                <textarea
                  id={instructionId}
                  aria-label="Instruction"
                  value={step.instruction}
                  rows={2}
                  aria-invalid={Boolean(instructionError) || undefined}
                  aria-describedby={instructionError ? `${instructionId}-error` : undefined}
                  onChange={(event) => {
                    updateStep(index, { instruction: event.target.value });
                  }}
                  className={`${textareaClassName} min-h-20`}
                />
                <FieldError id={`${instructionId}-error`} message={instructionError} />
                <FieldError message={stepIdError} />
              </div>
              <RecipePhotoField
                id={`${baseId}-step-photo-${step.key}`}
                label={`Step ${index + 1} photo`}
                previewAlt={`Step ${index + 1} photo preview`}
                removeLabel={`Remove step ${index + 1} photo`}
                photo={step.photo}
                error={errors[`stepPhoto_${index}`] ?? errors[`steps[${index}].photoId`]}
                onChange={(photo) => {
                  updateStep(index, { photo });
                }}
              />
              <div className="flex flex-wrap items-center gap-2">
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="h-9 rounded-xl px-3"
                  disabled={index === 0}
                  onClick={() => {
                    moveStep(index, -1);
                  }}
                >
                  Move up
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="h-9 rounded-xl px-3"
                  disabled={index === values.steps.length - 1}
                  onClick={() => {
                    moveStep(index, 1);
                  }}
                >
                  Move down
                </Button>
                <Button
                  type="button"
                  variant="destructive"
                  size="sm"
                  className="h-9 rounded-xl px-3"
                  onClick={() => {
                    removeStep(index);
                  }}
                >
                  Remove step
                </Button>
              </div>
            </fieldset>
          );
        })}
      </section>

      {formError ? (
        <Alert variant="destructive" className="rounded-xl border-destructive/25 bg-destructive/5">
          <AlertDescription className="text-destructive">{formError}</AlertDescription>
        </Alert>
      ) : null}

      <div className="flex flex-wrap items-center gap-2">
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
      </div>
    </form>
  );
}
