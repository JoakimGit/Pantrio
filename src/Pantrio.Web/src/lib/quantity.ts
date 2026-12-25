import { z } from 'zod';
import type { SupportedUnit } from '@/api/inventory';

export function formatQuantity(quantity: string) {
  if (!quantity.includes('.')) {
    return quantity;
  }
  return quantity.replace(/0+$/, '').replace(/\.$/, '');
}

function shiftDecimalLeft(value: string, places: number) {
  const [whole = '0', fraction = ''] = value.split('.');
  const digits = `${whole}${fraction}`.replace(/^0+(?=\d)/, '');
  const scale = fraction.length + places;
  const padded = digits.padStart(scale + 1, '0');
  return `${padded.slice(0, -scale)}.${padded.slice(-scale)}`;
}

export function formatDisplayQuantity(
  quantity: string,
  unit: SupportedUnit,
): { quantity: string; unit: SupportedUnit } {
  if (unit === 'ml' && Number(quantity) >= 1000) {
    return { quantity: formatQuantity(shiftDecimalLeft(quantity, 3)), unit: 'l' };
  }
  if (unit === 'g' && Number(quantity) >= 1000) {
    return { quantity: formatQuantity(shiftDecimalLeft(quantity, 3)), unit: 'kg' };
  }
  return { quantity: formatQuantity(quantity), unit };
}

export const quantitySchema = z
  .string()
  .trim()
  .min(1, 'Quantity is required.')
  .regex(/^\d+(?:\.\d{1,6})?$/, 'Enter a positive quantity with up to six decimal places.')
  .refine((value) => Number(value) > 0, {
    message: 'Enter a positive quantity with up to six decimal places.',
  });
