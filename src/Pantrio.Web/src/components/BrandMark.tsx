import type { ComponentProps } from 'react';
import { cn } from '@/lib/utils';

export function BrandMark({ className, ...props }: ComponentProps<'span'>) {
  return (
    <span
      aria-hidden="true"
      className={cn(
        'grid size-12 place-items-center rounded-2xl bg-primary font-serif text-2xl font-bold text-primary-foreground shadow-[0_8px_20px_rgba(47,107,79,0.28)]',
        className,
      )}
      {...props}
    >
      P
    </span>
  );
}
