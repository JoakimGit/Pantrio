import fs from 'node:fs';
import { z } from 'zod';
import { stateFile } from './paths';

const e2eStateSchema = z.object({
  apiUrl: z.string(),
  spaUrl: z.string(),
  password: z.string(),
  cookieName: z.string(),
  apiPid: z.number(),
  spaPid: z.number(),
  containerName: z.string(),
});

export type E2EState = z.infer<typeof e2eStateSchema>;

export function readE2EState() {
  const state: unknown = JSON.parse(fs.readFileSync(stateFile, 'utf8'));
  return e2eStateSchema.parse(state);
}
