import { execFileSync, spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import https from 'node:https';
import net from 'node:net';
import path from 'node:path';
import { generate } from 'selfsigned';
import { e2eRoot, repoRoot, stateFile, tmpDir } from './paths';

const API_PASSWORD = 'correct horse battery staple';
const SQL_SA_PASSWORD = 'Pantrio_e2e_SA_Password1!';
const SQL_IMAGE = 'mcr.microsoft.com/mssql/server:2022-latest';

interface StartedResource {
  containerName?: string;
  pids: number[];
}

export default async function globalSetup(): Promise<void> {
  fs.mkdirSync(tmpDir, { recursive: true });
  const started: StartedResource = { pids: [] };

  try {
    const apiPort = await getFreePort();
    const spaPort = await getFreePort();
    const apiUrl = `https://127.0.0.1:${apiPort}`;
    const spaUrl = `https://localhost:${spaPort}`;

    const certPath = path.join(tmpDir, 'cert.pem');
    const keyPath = path.join(tmpDir, 'key.pem');
    const pems = await generate([{ name: 'commonName', value: 'localhost' }], {
      keySize: 2048,
      algorithm: 'sha256',
      extensions: [
        { name: 'basicConstraints', cA: false },
        { name: 'keyUsage', digitalSignature: true, keyEncipherment: true },
        { name: 'extKeyUsage', serverAuth: true },
        {
          name: 'subjectAltName',
          altNames: [
            { type: 2, value: 'localhost' },
            { type: 7, ip: '127.0.0.1' },
          ],
        },
      ],
    });
    fs.writeFileSync(certPath, pems.cert);
    fs.writeFileSync(keyPath, pems.private);

    spawnSyncOrThrow('dotnet', ['build', 'src/Pantrio.Api/Pantrio.Api.csproj', '-c', 'Release', '--nologo'], {
      cwd: repoRoot,
    });

    const spaEnv = { ...process.env, VITE_API_BASE_URL: apiUrl };
    if (process.platform === 'win32') {
      spawnSyncOrThrow('cmd.exe', ['/d', '/s', '/c', 'pnpm run build'], {
        cwd: path.join(repoRoot, 'src', 'Pantrio.Web'),
        env: spaEnv,
      });
    } else {
      spawnSyncOrThrow('pnpm', ['run', 'build'], {
        cwd: path.join(repoRoot, 'src', 'Pantrio.Web'),
        env: spaEnv,
      });
    }

    const sqlPort = await getFreePort();
    const containerName = `pantrio-e2e-sql-${Date.now()}`;
    execFileSync(
      'docker',
      [
        'run',
        '-d',
        '--rm',
        '--name',
        containerName,
        '-e',
        'ACCEPT_EULA=Y',
        '-e',
        `MSSQL_SA_PASSWORD=${SQL_SA_PASSWORD}`,
        '-p',
        `127.0.0.1:${sqlPort}:1433`,
        SQL_IMAGE,
      ],
      { encoding: 'utf8' },
    );
    started.containerName = containerName;
    await waitForSqlServer(containerName, 120_000);

    const apiDll = path.join(repoRoot, 'src', 'Pantrio.Api', 'bin', 'Release', 'net11.0', 'Pantrio.Api.dll');
    const passwordHash = execFileSync('dotnet', [apiDll, 'hash-password', API_PASSWORD], {
      cwd: repoRoot,
      encoding: 'utf8',
    }).trim();

    const connectionString =
      `Server=127.0.0.1,${sqlPort};Database=PantrioE2E;User Id=sa;Password=${SQL_SA_PASSWORD};` +
      'Encrypt=True;TrustServerCertificate=True';

    const apiLogFd = fs.openSync(path.join(tmpDir, 'api.log'), 'a');
    const apiProcess = spawn('dotnet', [apiDll], {
      cwd: repoRoot,
      detached: true,
      stdio: ['ignore', apiLogFd, apiLogFd],
      env: {
        ...process.env,
        ASPNETCORE_ENVIRONMENT: 'Production',
        ASPNETCORE_URLS: apiUrl,
        Kestrel__Certificates__Default__Path: certPath,
        Kestrel__Certificates__Default__KeyPath: keyPath,
        ConnectionStrings__pantrio: connectionString,
        Auth__PasswordHash: passwordHash,
        Cors__AllowedOrigins__0: spaUrl,
        Logging__LogLevel__Default: 'Warning',
      },
    });
    apiProcess.unref();
    if (!apiProcess.pid) {
      throw new Error('Failed to start the API process.');
    }
    started.pids.push(apiProcess.pid);
    await waitForHttps(`${apiUrl}/api/auth/session`, [401], apiProcess.pid, 60_000);

    const spaLogFd = fs.openSync(path.join(tmpDir, 'spa.log'), 'a');
    const spaProcess = spawn('node', [path.join(e2eRoot, 'server', 'static-server.mjs')], {
      cwd: e2eRoot,
      detached: true,
      stdio: ['ignore', spaLogFd, spaLogFd],
      env: {
        ...process.env,
        SPA_PORT: String(spaPort),
        SPA_DIST: path.join(repoRoot, 'src', 'Pantrio.Web', 'dist'),
        CERT_PATH: certPath,
        KEY_PATH: keyPath,
      },
    });
    spaProcess.unref();
    if (!spaProcess.pid) {
      throw new Error('Failed to start the SPA test server.');
    }
    started.pids.push(spaProcess.pid);
    await waitForHttps(`${spaUrl}/`, [200], spaProcess.pid, 20_000);

    fs.writeFileSync(
      stateFile,
      JSON.stringify(
        {
          apiUrl,
          spaUrl,
          password: API_PASSWORD,
          cookieName: 'pantrio_session',
          apiPid: apiProcess.pid,
          spaPid: spaProcess.pid,
          containerName,
        },
        null,
        2,
      ),
    );
  } catch (error) {
    cleanup(started);
    throw error;
  }
}

function cleanup(started: StartedResource): void {
  for (const pid of started.pids) {
    try {
      process.kill(pid);
    } catch {
      // Already stopped.
    }
  }
  if (started.containerName) {
    spawnSync('docker', ['rm', '-f', started.containerName], { stdio: 'ignore' });
  }
}

function spawnSyncOrThrow(command: string, args: string[], options: Parameters<typeof spawnSync>[2]): void {
  const result = spawnSync(command, args, { stdio: 'inherit', ...options });
  if (result.status !== 0) {
    throw new Error(`${command} ${args.join(' ')} failed with exit code ${result.status}`);
  }
}

async function getFreePort(): Promise<number> {
  return await new Promise<number>((resolve, reject) => {
    const server = net.createServer();
    server.once('error', reject);
    server.listen(0, '127.0.0.1', () => {
      const address = server.address();
      if (!address || typeof address === 'string') {
        server.close();
        reject(new Error('Unable to allocate a free port.'));
        return;
      }
      const { port } = address;
      server.close(() => resolve(port));
    });
  });
}

async function waitForSqlServer(containerName: string, timeoutMs: number): Promise<void> {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    const logs = spawnSync('docker', ['logs', containerName], { encoding: 'utf8' });
    const output = `${logs.stdout ?? ''}\n${logs.stderr ?? ''}`;
    if (/SQL Server is now ready for client connections|Recovery is complete/i.test(output)) {
      return;
    }
    await delay(1000);
  }
  throw new Error(`SQL Server container ${containerName} did not become ready in time.`);
}

async function waitForHttps(url: string, expectedStatuses: number[], pid: number, timeoutMs: number): Promise<void> {
  const deadline = Date.now() + timeoutMs;
  let lastError = 'no response';
  while (Date.now() < deadline) {
    try {
      process.kill(pid, 0);
    } catch {
      throw new Error(`Process ${pid} exited before ${url} became ready.`);
    }

    const status = await new Promise<number | null>((resolve) => {
      const request = https.get(url, { rejectUnauthorized: false }, (response) => {
        response.resume();
        resolve(response.statusCode ?? null);
      });
      request.on('error', (error) => {
        lastError = error.message;
        resolve(null);
      });
      request.setTimeout(2000, () => {
        request.destroy();
        resolve(null);
      });
    });

    if (status !== null && expectedStatuses.includes(status)) {
      return;
    }
    if (status !== null) {
      lastError = `unexpected status ${status}`;
    }
    await delay(500);
  }
  throw new Error(`${url} was not ready within ${timeoutMs}ms (${lastError}).`);
}

function delay(ms: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms));
}
