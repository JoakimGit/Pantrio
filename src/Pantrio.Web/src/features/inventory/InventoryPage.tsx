import { useMemo, useState } from 'react';
import { useSuspenseQuery } from '@tanstack/react-query';
import { getRouteApi } from '@tanstack/react-router';
import { PlusIcon } from 'lucide-react';
import { ingredientsQueryOptions } from '@/api/ingredients';
import { inventoryQueryOptions, type InventoryItem } from '@/api/inventory';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { InventoryCreateForm } from './InventoryCreateForm';
import { InventoryRow } from './InventoryRow';
import type { InventorySort } from './inventorySearch';

const sortSelectClassName =
  'h-10 w-full rounded-xl border border-input bg-white px-3 text-base outline-none transition-colors focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50';

const inventoryRoute = getRouteApi('/_app/inventory');

function compareIngredientNames(left: InventoryItem, right: InventoryItem) {
  return left.ingredientName.localeCompare(right.ingredientName, undefined, { sensitivity: 'base' });
}

function compareExpirationDates(left: InventoryItem, right: InventoryItem) {
  if (left.expirationDate === right.expirationDate) {
    return 0;
  }
  if (!left.expirationDate) {
    return 1;
  }
  if (!right.expirationDate) {
    return -1;
  }
  return left.expirationDate.localeCompare(right.expirationDate);
}

export function InventoryPage() {
  const { data: items } = useSuspenseQuery(inventoryQueryOptions);
  const { data: ingredients } = useSuspenseQuery(ingredientsQueryOptions);
  const search = inventoryRoute.useSearch();
  const navigate = inventoryRoute.useNavigate();
  const [notice, setNotice] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const searchFilter = search.ingredient ?? '';
  const [filterInput, setFilterInput] = useState(searchFilter);
  const [syncedFilter, setSyncedFilter] = useState(searchFilter);
  if (searchFilter !== syncedFilter) {
    setSyncedFilter(searchFilter);
    setFilterInput(searchFilter);
  }

  const filterText = searchFilter.trim().toLowerCase();
  const sort = search.sort ?? 'ingredient';

  const visibleItems = useMemo(() => {
    const filtered = filterText
      ? items.filter((item) => item.ingredientName.toLowerCase().includes(filterText))
      : items;
    return [...filtered].sort((left, right) => {
      const primary =
        sort === 'expiration'
          ? compareExpirationDates(left, right)
          : compareIngredientNames(left, right);
      if (primary !== 0) {
        return primary;
      }
      const secondary =
        sort === 'expiration'
          ? compareIngredientNames(left, right)
          : compareExpirationDates(left, right);
      if (secondary !== 0) {
        return secondary;
      }
      return left.id.localeCompare(right.id);
    });
  }, [filterText, items, sort]);

  function updateFilter(value: string) {
    setFilterInput(value);
    void navigate({
      search: (previous) => ({
        ...previous,
        ingredient: value === '' ? undefined : value,
      }),
      replace: true,
    });
  }

  function updateSort(value: InventorySort) {
    void navigate({
      search: (previous) => ({
        ...previous,
        sort: value === 'ingredient' ? undefined : value,
      }),
      replace: true,
    });
  }

  return (
    <section aria-labelledby="inventory-title" className="grid gap-6">
      <header>
        <p className="text-xs font-bold uppercase tracking-[0.12em] text-primary">Pantry</p>
        <h1
          id="inventory-title"
          className="mt-2 font-heading text-[clamp(1.9rem,4vw,2.5rem)] leading-tight font-semibold tracking-[-0.015em]"
        >
          Inventory
        </h1>
        <p className="mt-3 max-w-[640px] text-base text-muted-foreground">
          Track what you have on hand. Quantities are stored in canonical units, matching items merge
          automatically, and past expiration dates stay visible until you remove them.
        </p>
      </header>

      <Card className="gap-0 rounded-3xl border border-border py-7 shadow-[0_24px_60px_rgba(34,48,42,0.12)] ring-0">
        <CardHeader className="gap-0 px-7">
          <CardTitle className="font-heading text-xl">Your inventory</CardTitle>
          <CardAction>
            <Button
              type="button"
              className="h-10 rounded-xl px-4"
              onClick={() => {
                setCreating(true);
              }}
            >
              <PlusIcon />
              New inventory item
            </Button>
          </CardAction>
        </CardHeader>
        <CardContent className="grid gap-4 px-7 pt-5">
          <div className="grid gap-3 sm:grid-cols-[minmax(0,1fr)_minmax(180px,auto)] sm:items-end">
            <div className="grid gap-2">
              <Label htmlFor="inventory-filter" className="text-sm font-semibold">
                Filter by ingredient
              </Label>
              <Input
                id="inventory-filter"
                value={filterInput}
                placeholder="e.g. Tomato"
                onChange={(event) => {
                  updateFilter(event.target.value);
                }}
                className="h-10 rounded-xl bg-white px-3.5 text-base"
              />
            </div>
            <div className="grid gap-2">
              <Label htmlFor="inventory-sort" className="text-sm font-semibold">
                Sort by
              </Label>
              <select
                id="inventory-sort"
                value={sort}
                onChange={(event) => {
                  updateSort(event.target.value as InventorySort);
                }}
                className={sortSelectClassName}
              >
                <option value="ingredient">Ingredient name</option>
                <option value="expiration">Expiration date</option>
              </select>
            </div>
          </div>

          {notice ? (
            <Alert role="status" className="rounded-xl border-border bg-secondary/60">
              <AlertDescription className="text-secondary-foreground">{notice}</AlertDescription>
            </Alert>
          ) : null}

          {items.length === 0 ? (
            <p className="text-sm text-muted-foreground">
              No inventory items yet. Add one to start tracking what you have.
            </p>
          ) : visibleItems.length === 0 ? (
            <p className="text-sm text-muted-foreground">No inventory items match this filter.</p>
          ) : (
            <ul aria-label="Inventory" className="divide-y divide-border">
              {visibleItems.map((item) => (
                <InventoryRow
                  key={item.id}
                  item={item}
                  ingredients={ingredients}
                  onFeedback={setNotice}
                />
              ))}
            </ul>
          )}
        </CardContent>
      </Card>

      <Dialog open={creating} onOpenChange={setCreating}>
        <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto rounded-3xl p-6 sm:max-w-2xl sm:p-7">
          <DialogHeader className="gap-2">
            <DialogTitle className="font-heading text-xl">Add an inventory item</DialogTitle>
            <DialogDescription>
              Pick an ingredient, enter a positive quantity and unit, and optionally record an
              expiration date with its kind. Matching items combine automatically.
            </DialogDescription>
          </DialogHeader>
          <InventoryCreateForm
            ingredients={ingredients}
            onFeedback={setNotice}
            onSuccess={() => {
              setCreating(false);
            }}
            onCancel={() => {
              setCreating(false);
            }}
          />
        </DialogContent>
      </Dialog>
    </section>
  );
}
