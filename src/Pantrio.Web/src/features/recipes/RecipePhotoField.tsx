import { useEffect, useMemo } from 'react';
import { resolveApiUrl } from '@/api/client';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import type { RecipePhotoValues } from './recipeValidation';

interface RecipePhotoFieldProps {
  id: string;
  label: string;
  previewAlt: string;
  removeLabel: string;
  photo: RecipePhotoValues;
  error?: string;
  onChange: (photo: RecipePhotoValues) => void;
}

export function RecipePhotoField({
  id,
  label,
  previewAlt,
  removeLabel,
  photo,
  error,
  onChange,
}: RecipePhotoFieldProps) {
  const filePreviewUrl = useMemo(
    () => (photo.file ? URL.createObjectURL(photo.file) : null),
    [photo.file],
  );

  useEffect(
    () => () => {
      if (filePreviewUrl) {
        URL.revokeObjectURL(filePreviewUrl);
      }
    },
    [filePreviewUrl],
  );

  const previewUrl = photo.file
    ? filePreviewUrl
    : photo.existingUrl
      ? resolveApiUrl(photo.existingUrl)
      : null;
  const hasPhoto = Boolean(previewUrl);

  return (
    <div className="grid gap-2">
      <Label htmlFor={id} className="text-sm font-semibold">
        {label}
      </Label>
      {previewUrl ? (
        <img
          src={previewUrl}
          alt={previewAlt}
          className="h-40 w-full max-w-md rounded-2xl border border-border bg-muted/30 object-cover"
        />
      ) : null}
      <div className="flex flex-wrap items-center gap-2">
        <input
          id={id}
          type="file"
          accept="image/jpeg,image/png,image/webp"
          aria-invalid={Boolean(error) || undefined}
          aria-describedby={error ? `${id}-error` : undefined}
          onChange={(event) => {
            const input = event.currentTarget;
            const file = input.files?.[0];
            input.value = '';
            if (file) {
              onChange({ file });
            }
          }}
          className="block w-full max-w-md cursor-pointer rounded-xl border border-input bg-white px-3.5 py-2 text-sm text-foreground outline-none transition-colors file:mr-3 file:rounded-lg file:border-0 file:bg-secondary file:px-3 file:py-1.5 file:text-sm file:font-medium file:text-secondary-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive"
        />
        {hasPhoto ? (
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="h-9 rounded-xl px-3"
            onClick={() => {
              onChange({});
            }}
          >
            {removeLabel}
          </Button>
        ) : null}
      </div>
      <p className="text-xs text-muted-foreground">JPEG, PNG, or WebP up to 10 MB.</p>
      {error ? (
        <p id={`${id}-error`} className="text-sm text-destructive" role="alert">
          {error}
        </p>
      ) : null}
    </div>
  );
}
