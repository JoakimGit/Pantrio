import type { ExpirationKind, InventoryItem } from '@/api/inventory';
import { formatQuantity } from '@/lib/quantity';

export { formatQuantity };

export function expirationKindLabel(kind: ExpirationKind) {
  switch (kind) {
    case 'useBy':
      return 'Use by';
    case 'bestBefore':
      return 'Best before';
    case 'unknown':
      return 'Unknown';
  }
}

export function expirationSummary(item: Pick<InventoryItem, 'expirationDate' | 'expirationKind'>) {
  if (!item.expirationDate) {
    return undefined;
  }
  return `${expirationKindLabel(item.expirationKind ?? 'unknown')}: ${item.expirationDate}`;
}

export function inventoryItemLabel(
  item: Pick<InventoryItem, 'ingredientName' | 'quantity' | 'unit' | 'expirationDate'>,
) {
  const expiration = item.expirationDate ? `, ${item.expirationDate}` : '';
  return `${item.ingredientName} (${formatQuantity(item.quantity)} ${item.unit}${expiration})`;
}

export function addedInventoryFeedback(item: InventoryItem) {
  return `Added ${item.ingredientName}: ${formatQuantity(item.quantity)} ${item.unit}.`;
}

export function updatedInventoryFeedback(item: InventoryItem) {
  return `Updated ${item.ingredientName}.`;
}

export function mergedInventoryFeedback(item: InventoryItem) {
  return `Merged with the existing ${item.ingredientName} item; quantity is now ${formatQuantity(item.quantity)} ${item.unit}.`;
}

export function deletedInventoryFeedback(item: InventoryItem) {
  return `Removed ${item.ingredientName} from inventory.`;
}
