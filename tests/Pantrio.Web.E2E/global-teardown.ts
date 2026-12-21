import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import { readE2EState } from './e2e-state';
import { stateFile } from './paths';

export default async function globalTeardown(): Promise<void> {
  if (!fs.existsSync(stateFile)) {
    return;
  }

  const state = readE2EState();
  for (const pid of [state.apiPid, state.spaPid]) {
    try {
      process.kill(pid);
    } catch {
      // Already stopped.
    }
  }
  spawnSync('docker', ['rm', '-f', state.containerName], { stdio: 'ignore' });
  fs.rmSync(stateFile, { force: true });
}
