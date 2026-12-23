import { z } from 'zod';

const loginSearchSchema = z.object({
  redirect: z.string().optional(),
});

export function validateLoginSearch(search: Record<string, unknown>) {
  const result = loginSearchSchema.safeParse(search);
  return result.success ? result.data : {};
}
