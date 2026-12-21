import fs from 'node:fs';
import { stateFile } from './paths';

export interface E2EState {
  apiUrl: string;
  spaUrl: string;
  password: string;
  cookieName: string;
  apiPid: number;
  spaPid: number;
  containerName: string;
}

export function readE2EState(): E2EState {
  return JSON.parse(fs.readFileSync(stateFile, 'utf8')) as E2EState;
}
