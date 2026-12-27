import { StarIcon } from 'lucide-react';
import { cn } from 'cn';

const MAX_RATING = 5;

interface RatingStarsProps {
  rating: number;
  className?: string;
}

export function RatingStars({ rating, className }: RatingStarsProps) {
  return (
    <span
      role="img"
      aria-label={`Rated ${rating} out of ${MAX_RATING}`}
      className={cn('inline-flex items-center gap-0.5', className)}
    >
      {Array.from({ length: MAX_RATING }, (_, index) => (
        <StarIcon
          key={index}
          aria-hidden="true"
          className={cn(
            'size-4',
            index < rating ? 'fill-current text-primary' : 'text-muted-foreground/40',
          )}
        />
      ))}
    </span>
  );
}
