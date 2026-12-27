import type { Tag } from '@/api/tags';

interface RecipeTagsProps {
  tags: ReadonlyArray<Tag>;
  title: string;
}

export function RecipeTags({ tags, title }: RecipeTagsProps) {
  if (tags.length === 0) {
    return null;
  }

  return (
    <div aria-label={`Tags for ${title}`} className="flex flex-wrap gap-1.5" role="group">
      {tags.map((tag) => (
        <span
          key={tag.id}
          className="rounded-full bg-secondary px-2.5 py-0.5 text-sm font-medium text-secondary-foreground"
        >
          {tag.name}
        </span>
      ))}
    </div>
  );
}
