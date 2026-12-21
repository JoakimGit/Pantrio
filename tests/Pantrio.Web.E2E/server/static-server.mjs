import fs from 'node:fs';
import https from 'node:https';
import path from 'node:path';

const port = Number(process.env.SPA_PORT);
const distDir = path.resolve(process.env.SPA_DIST);
const cert = fs.readFileSync(process.env.CERT_PATH);
const key = fs.readFileSync(process.env.KEY_PATH);

const contentTypes = {
  '.css': 'text/css; charset=utf-8',
  '.html': 'text/html; charset=utf-8',
  '.ico': 'image/x-icon',
  '.js': 'text/javascript; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.png': 'image/png',
  '.svg': 'image/svg+xml',
  '.webp': 'image/webp',
};

const server = https.createServer({ cert, key }, (request, response) => {
  const url = new URL(request.url ?? '/', 'https://localhost');
  const requested = path.join(distDir, decodeURIComponent(url.pathname));

  if (!requested.startsWith(distDir)) {
    response.writeHead(403).end();
    return;
  }

  let filePath = requested;
  if (!fs.existsSync(filePath) || fs.statSync(filePath).isDirectory()) {
    if (path.extname(url.pathname)) {
      response.writeHead(404).end();
      return;
    }
    filePath = path.join(distDir, 'index.html');
  }

  response.writeHead(200, {
    'Cache-Control': 'no-store',
    'Content-Type': contentTypes[path.extname(filePath)] ?? 'application/octet-stream',
  });
  fs.createReadStream(filePath).pipe(response);
});

server.listen(port, () => {
  console.log(`Pantrio SPA test server listening on ${port}`);
});
