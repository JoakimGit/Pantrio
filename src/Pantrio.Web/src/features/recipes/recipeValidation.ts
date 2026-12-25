import { z } from 'zod';
import { ApiError } from '@/api/client';
import { supportedUnits, type SupportedUnit } from '@/api/inventory';
import type { Recipe, RecipeInput, RecipeMediaInput } from '@/api/recipes';
import { formatDisplayQuantity, quantitySchema } from '@/lib/quantity';

export interface RecipeIngredientLineValues {
  key: string;
  kind: 'ingredient' | 'empty';
  ingredientId: string;
  quantity: string;
  unit: SupportedUnit;
  note: string;
}

export interface RecipePhotoValues {
  existingId?: string;
  existingUrl?: string;
  file?: File;
}

export interface RecipeStepValues {
  key: string;
  id?: string;
  instruction: string;
  photo: RecipePhotoValues;
}

export interface RecipeFormValues {
  title: string;
  rating: string;
  prepTimeMinutes: string;
  cookTimeMinutes: string;
  servings: string;
  notes: string;
  coverPhoto: RecipePhotoValues;
  tagIds: string[];
  ingredients: RecipeIngredientLineValues[];
  steps: RecipeStepValues[];
}

const positiveIntegerSchema = z
  .string()
  .trim()
  .regex(/^\d+$/, 'Enter a positive whole number.')
  .refine((value) => Number(value) > 0, {
    message: 'Enter a positive whole number.',
  });

export function newIngredientLine(): RecipeIngredientLineValues {
  return {
    key: crypto.randomUUID(),
    kind: 'ingredient',
    ingredientId: '',
    quantity: '',
    unit: 'g',
    note: '',
  };
}

export function newEmptyLine(): RecipeIngredientLineValues {
  return {
    key: crypto.randomUUID(),
    kind: 'empty',
    ingredientId: '',
    quantity: '',
    unit: 'g',
    note: '',
  };
}

export function newStep(): RecipeStepValues {
  return { key: crypto.randomUUID(), instruction: '', photo: {} };
}

export function emptyRecipeFormValues(): RecipeFormValues {
  return {
    title: '',
    rating: '',
    prepTimeMinutes: '',
    cookTimeMinutes: '',
    servings: '',
    notes: '',
    coverPhoto: {},
    tagIds: [],
    ingredients: [newIngredientLine()],
    steps: [newStep()],
  };
}

function photoValuesFromRecipe(photoId?: string, photoUrl?: string): RecipePhotoValues {
  return {
    ...(photoId ? { existingId: photoId } : {}),
    ...(photoUrl ? { existingUrl: photoUrl } : {}),
  };
}

export function recipeFormValuesFromRecipe(recipe: Recipe): RecipeFormValues {
  const ingredients: RecipeIngredientLineValues[] = [];
  let previousPosition = 0;
  for (const line of recipe.ingredients) {
    for (let position = previousPosition + 1; position < line.position; position += 1) {
      ingredients.push(newEmptyLine());
    }
    const displayQuantity = formatDisplayQuantity(line.quantity, line.unit);
    ingredients.push({
      key: crypto.randomUUID(),
      kind: 'ingredient',
      ingredientId: line.ingredientId,
      quantity: displayQuantity.quantity,
      unit: displayQuantity.unit,
      note: line.note ?? '',
    });
    previousPosition = line.position;
  }
  if (ingredients.length === 0) {
    ingredients.push(newIngredientLine());
  }

  return {
    title: recipe.title,
    rating: recipe.rating === undefined ? '' : String(recipe.rating),
    prepTimeMinutes:
      recipe.prepTimeMinutes === undefined ? '' : String(recipe.prepTimeMinutes),
    cookTimeMinutes:
      recipe.cookTimeMinutes === undefined ? '' : String(recipe.cookTimeMinutes),
    servings: recipe.servings === undefined ? '' : String(recipe.servings),
    notes: recipe.notes ?? '',
    coverPhoto: photoValuesFromRecipe(recipe.coverPhotoId, recipe.coverPhotoUrl),
    tagIds: recipe.tags.map((tag) => tag.id),
    ingredients,
    steps: recipe.steps.map((step) => ({
      key: crypto.randomUUID(),
      id: step.id,
      instruction: step.instruction,
      photo: photoValuesFromRecipe(step.photoId, step.photoUrl),
    })),
  };
}

export function validateRecipeForm(values: RecipeFormValues) {
  const errors: Record<string, string> = {};

  const title = values.title.trim();
  if (title.length === 0) {
    errors.title = 'Title is required.';
  } else if (title.length > 200) {
    errors.title = 'Title must be 200 characters or fewer.';
  }

  if (values.rating !== '' && !/^[1-5]$/.test(values.rating)) {
    errors.rating = 'Rating must be a whole number from 1 through 5.';
  }

  validatePositiveInteger(values.prepTimeMinutes, 'prepTimeMinutes', errors);
  validatePositiveInteger(values.cookTimeMinutes, 'cookTimeMinutes', errors);
  validatePositiveInteger(values.servings, 'servings', errors);

  if (values.notes.trim().length > 4000) {
    errors.notes = 'Notes must be 4000 characters or fewer.';
  }

  if (!values.ingredients.some((line) => line.kind === 'ingredient')) {
    errors.ingredients = 'At least one ingredient line is required.';
  }
  values.ingredients.forEach((line, index) => {
    if (line.kind === 'empty') {
      return;
    }
    const prefix = `ingredients[${index}]`;
    if (line.ingredientId === '') {
      errors[`${prefix}.ingredientId`] = 'Select an ingredient.';
    }
    const quantityResult = quantitySchema.safeParse(line.quantity);
    if (!quantityResult.success) {
      errors[`${prefix}.quantity`] = quantityResult.error.issues[0]?.message ?? 'Enter a valid quantity.';
    }
    if (!supportedUnits.includes(line.unit)) {
      errors[`${prefix}.unit`] = 'Select a supported unit.';
    }
    if (line.note.trim().length > 500) {
      errors[`${prefix}.note`] = 'Note must be 500 characters or fewer.';
    }
  });

  if (values.steps.length === 0) {
    errors.steps = 'At least one recipe step is required.';
  }
  values.steps.forEach((step, index) => {
    if (step.instruction.trim().length === 0) {
      errors[`steps[${index}].instruction`] = 'Instruction is required.';
    }
  });

  return errors;
}

export function toRecipeInput(values: RecipeFormValues, isUpdate: boolean): RecipeInput {
  const notes = values.notes.trim();
  return {
    title: values.title.trim(),
    ...(values.rating === '' ? {} : { rating: Number(values.rating) }),
    ...(values.prepTimeMinutes.trim() === ''
      ? {}
      : { prepTimeMinutes: Number(values.prepTimeMinutes.trim()) }),
    ...(values.cookTimeMinutes.trim() === ''
      ? {}
      : { cookTimeMinutes: Number(values.cookTimeMinutes.trim()) }),
    ...(values.servings.trim() === '' ? {} : { servings: Number(values.servings.trim()) }),
    ...(notes === '' ? {} : { notes }),
    ...(isUpdate
      ? { coverPhotoId: values.coverPhoto.file ? null : (values.coverPhoto.existingId ?? null) }
      : {}),
    tagIds: values.tagIds,
    ingredients: values.ingredients.map((line) => {
      if (line.kind === 'empty') {
        return { sectionBreak: true as const };
      }
      const note = line.note.trim();
      return {
        ingredientId: line.ingredientId,
        quantity: line.quantity.trim(),
        unit: line.unit,
        ...(note === '' ? {} : { note }),
      };
    }),
    steps: values.steps.map((step) => ({
      ...(step.id ? { id: step.id } : {}),
      ...(isUpdate && step.id
        ? { photoId: step.photo.file ? null : (step.photo.existingId ?? null) }
        : {}),
      instruction: step.instruction.trim(),
    })),
  };
}

export function toRecipeMedia(values: RecipeFormValues): RecipeMediaInput {
  const stepPhotos: Record<number, File> = {};
  values.steps.forEach((step, index) => {
    if (step.photo.file) {
      stepPhotos[index] = step.photo.file;
    }
  });
  return {
    ...(values.coverPhoto.file ? { coverPhoto: values.coverPhoto.file } : {}),
    stepPhotos,
  };
}

export interface RecipeFormError {
  fields: Record<string, string>;
  form?: string;
}

export function describeRecipeError(error: unknown, fallbackPhotoField?: string): RecipeFormError {
  if (error instanceof ApiError) {
    if (error.status === 400) {
      const fields: Record<string, string> = {};
      const otherMessages: string[] = [];
      for (const [key, messages] of Object.entries(error.fieldErrors)) {
        const first = messages[0];
        if (!first) {
          continue;
        }
        if (isKnownRecipeFieldKey(key)) {
          fields[key] = first;
        } else {
          otherMessages.push(first);
        }
      }
      const form = otherMessages.length > 0 ? otherMessages.join(' ') : undefined;
      if (Object.keys(fields).length > 0 || form) {
        return { fields, ...(form ? { form } : {}) };
      }
      return { fields: {}, form: error.detail ?? error.title };
    }
    if (error.status === 413 || error.status === 415) {
      const field =
        error.field && isKnownRecipeFieldKey(error.field) ? error.field : fallbackPhotoField;
      const message =
        error.detail ??
        (error.status === 413
          ? 'Photo exceeds the 10 MB upload limit.'
          : 'Photo must be a JPEG, PNG, or WebP image.');
      return field ? { fields: { [field]: message } } : { fields: {}, form: message };
    }
    if (error.status === 404) {
      return { fields: {}, form: 'This recipe no longer exists.' };
    }
    return { fields: {}, form: `Could not save recipe: ${error.title}` };
  }
  return {
    fields: {},
    form: 'Unable to reach the server. Check your connection and try again.',
  };
}

const knownRecipeFieldKey =
  /^(title|rating|prepTimeMinutes|cookTimeMinutes|servings|notes|tagIds|ingredients|steps|coverPhoto|coverPhotoId)$|^(ingredients|steps)\[\d+\]\.(ingredientId|quantity|unit|note|instruction|id|photoId)$|^stepPhoto_\d+$/;

function isKnownRecipeFieldKey(key: string) {
  return knownRecipeFieldKey.test(key);
}

function validatePositiveInteger(value: string, field: string, errors: Record<string, string>) {
  if (value.trim() === '') {
    return;
  }
  const result = positiveIntegerSchema.safeParse(value);
  if (!result.success) {
    errors[field] = result.error.issues[0]?.message ?? 'Enter a positive whole number.';
  }
}
