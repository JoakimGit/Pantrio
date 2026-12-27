import { CookingPotIcon } from 'lucide-react';
import { cn } from 'cn';
import { resolveApiUrl } from '@/api/client';

interface RecipeCoverProps {
  coverPhotoUrl?: string;
  className?: string;
}

export function RecipeCover({ coverPhotoUrl, className }: RecipeCoverProps) {
  if (coverPhotoUrl) {
    return (
      <img
        src={resolveApiUrl(coverPhotoUrl)}
        alt=""
        className={cn('bg-muted/30 object-cover', className)}
      />
    );
  }

  return (
    <div
      aria-hidden="true"
      className={cn(
        'grid place-items-center bg-[linear-gradient(135deg,var(--secondary)_0%,var(--muted)_100%)] text-primary/40',
        className,
      )}
    >
      <CookingPotIcon className="size-7" />
    </div>
  );
}
