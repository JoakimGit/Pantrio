import path from 'node:path';
import { fileURLToPath } from 'node:url';

export const e2eRoot = path.dirname(fileURLToPath(import.meta.url));
export const repoRoot = path.resolve(e2eRoot, '..', '..');
export const tmpDir = path.join(e2eRoot, '.tmp');
export const stateFile = path.join(tmpDir, 'state.json');
