import { z } from 'zod';

const loginSearchSchema = z.object({
  redirect: z.string().optional(),
});

export interface LoginSearch {
  redirect?: string;
}

export function validateLoginSearch(search: Record<string, unknown>): LoginSearch {
  const result = loginSearchSchema.safeParse(search);
  return result.success ? result.data : {};
}
