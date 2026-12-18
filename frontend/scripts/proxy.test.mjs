import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { createServer } from 'node:http';
import { test } from 'node:test';

test('the Angular API proxy forwards reads and explicitly allowed account POSTs only', { timeout: 45_000 }, async t => {
  const calls = [];
  const backend = createServer((request, response) => {
    calls.push({ method: request.method, url: request.url });
    response.writeHead(200, { 'Content-Type': 'application/json' });
    response.end(JSON.stringify({ positions: [] }));
  });
  backend.listen(0, '127.0.0.1');
  t.after(() => new Promise(resolve => backend.close(resolve)));
  await once(backend, 'listening', { signal: t.signal });

  const frontend = spawn(process.execPath, [
    'node_modules/@angular/cli/bin/ng.js', 'serve', '--host', '127.0.0.1', '--port', '0',
  ], {
    cwd: new URL('../', import.meta.url),
    env: { ...process.env, DOGFINDER_API_PORT: String(backend.address().port), FORCE_COLOR: '0' },
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  t.after(async () => {
    if (frontend.exitCode === null && frontend.signalCode === null && frontend.pid) {
      const exited = once(frontend, 'exit');
      frontend.kill();
      await exited;
    }
  });

  const baseUrl = await new Promise((resolve, reject) => {
    let output = '';
    for (const stream of [frontend.stdout, frontend.stderr]) {
      stream.setEncoding('utf8');
      stream.on('data', chunk => {
        output += chunk;
        const url = output.match(/Local:\s+(http:\/\/127\.0\.0\.1:\d+\/)/)?.[1];
        if (url) resolve(url);
      });
    }
    frontend.once('error', reject);
    frontend.once('exit', code => reject(new Error(`Angular dev server exited (${code})\n${output}`)));
  });

  const path = '/api/trackers/TEST/positions?limit=1';
  const url = new URL(path, baseUrl);
  const get = await fetch(url, { signal: t.signal });
  assert.equal(get.status, 200);
  assert.deepEqual(await get.json(), { positions: [] });

  const head = await fetch(url, { method: 'HEAD', signal: t.signal });
  assert.equal(head.status, 200);

  for (const method of ['POST', 'PUT', 'PATCH', 'DELETE', 'OPTIONS']) {
    const blocked = await fetch(url, { method, signal: t.signal });
    assert.equal(blocked.status, 404, method);
    await blocked.text();
  }
  const authPaths = ['/api/auth/register', '/api/auth/login', '/api/auth/logout', '/api/auth/apple/callback'];
  for (const authPath of authPaths) {
    const allowed = await fetch(new URL(authPath, baseUrl), { method: 'POST', signal: t.signal });
    assert.equal(allowed.status, 200);
    await allowed.text();
  }
  for (const authPath of ['/api/auth/other', '/api/auth/session']) {
    const blocked = await fetch(new URL(authPath, baseUrl), { method: 'POST', signal: t.signal });
    assert.equal(blocked.status, 404);
    await blocked.text();
  }
  assert.deepEqual(calls, [
    { method: 'GET', url: path }, { method: 'HEAD', url: path },
    ...authPaths.map(url => ({ method: 'POST', url })),
  ]);
});
