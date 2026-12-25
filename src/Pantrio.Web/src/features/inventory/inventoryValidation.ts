import { z } from 'zod';
import { ApiError } from '@/api/client';
import { expirationKinds, supportedUnits } from '@/api/inventory';
import { quantitySchema } from '@/lib/quantity';

export { errorMessage, firstErrorMessage } from '@/lib/formErrors';

export const inventoryFieldNames = [
  'ingredientId',
  'quantity',
  'unit',
  'expirationDate',
  'expirationKind',
] as const;

export type InventoryFieldName = (typeof inventoryFieldNames)[number];

const unitSchema = z.enum(supportedUnits);

const expirationKindSchema = z.enum(expirationKinds);

export function validateIngredientId(value: string) {
  return value ? undefined : 'Ingredient is required.';
}

export function validateQuantity(value: string) {
  const result = quantitySchema.safeParse(value);
  return result.success ? undefined : result.error.issues[0]?.message;
}

export function validateUnit(value: string) {
  return unitSchema.safeParse(value).success ? undefined : 'Select a supported unit.';
}

export function validateExpirationDate(value: string) {
  const trimmed = value.trim();
  if (trimmed === '') {
    return undefined;
  }
  return isValidIsoDate(trimmed) ? undefined : 'Enter a valid date.';
}

export function validateExpirationKind({
  expirationDate,
  expirationKind,
}: {
  expirationDate: string;
  expirationKind: string;
}) {
  if (expirationDate.trim() === '') {
    return expirationKind === '' ? undefined : 'Choose no expiration kind without a date.';
  }
  if (expirationKind === '') {
    return 'Expiration kind is required when an expiration date is present.';
  }
  return expirationKindSchema.safeParse(expirationKind).success
    ? undefined
    : 'Select use by, best before, or unknown.';
}

function isValidIsoDate(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return false;
  }
  const [year, month, day] = value.split('-').map(Number);
  const date = new Date(Date.UTC(year, month - 1, day));
  return (
    date.getUTCFullYear() === year &&
    date.getUTCMonth() === month - 1 &&
    date.getUTCDate() === day
  );
}

type InventoryFieldErrors = Partial<Record<InventoryFieldName, string>>;

export type InventoryFormError =
  | { kind: 'fields'; fields: InventoryFieldErrors }
  | { kind: 'form'; message: string };

const fieldNameSet = new Set<string>(inventoryFieldNames);

function isInventoryFieldName(value: string): value is InventoryFieldName {
  return fieldNameSet.has(value);
}

export function describeInventoryError({ error }: { error: unknown }): InventoryFormError {
  if (error instanceof ApiError) {
    if (error.status === 400) {
      const fields: InventoryFieldErrors = {};
      for (const [key, messages] of Object.entries(error.fieldErrors)) {
        const first = messages[0];
        if (isInventoryFieldName(key) && first) {
          fields[key] = first;
        }
      }
      if (Object.keys(fields).length > 0) {
        return { kind: 'fields', fields };
      }
      return { kind: 'form', message: error.detail ?? error.title };
    }
    if (error.status === 404) {
      return { kind: 'form', message: 'This inventory item no longer exists.' };
    }
    return { kind: 'form', message: `Could not save inventory item: ${error.title}` };
  }
  return {
    kind: 'form',
    message: 'Unable to reach the server. Check your connection and try again.',
  };
}
