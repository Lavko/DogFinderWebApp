import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';

const mode = process.argv[2];
if (!['generate', 'check'].includes(mode)) {
  throw new Error('Usage: node contracts/client.mjs <generate|check>');
}

process.chdir(import.meta.dirname);
const version = '7.28.0';
const sha256 = '5790e99b92fb0d3c423aebe524222fbb7b835e7088bafcc4f241f93f73845b00';
const jar = `openapi-generator-cli-${version}.jar`;
const work = mkdtempSync(join(tmpdir(), 'dogfinder-openapi-'));
const target = '../frontend/generated/tracking';
const run = (command, args) => execFileSync(command, args, { stdio: 'inherit' });

try {
  run('npx', ['--yes', '@redocly/cli@2.94.0', 'lint', 'openapi.yaml']);
  const path = join(work, jar);
  run('curl', ['-fsSL', '--retry', '2', '-o', path,
    `https://repo.maven.apache.org/maven2/org/openapitools/openapi-generator-cli/${version}/${jar}`]);
  if (createHash('sha256').update(readFileSync(path)).digest('hex') !== sha256) {
    throw new Error('Unexpected OpenAPI Generator checksum');
  }
  run('java', ['-jar', path, 'validate', '-i', 'openapi.yaml']);
  const output = join(work, 'output');
  run('java', ['-jar', path, 'generate', '-i', 'openapi.yaml', '-g', 'typescript-angular',
    '-o', output, '--additional-properties=ngVersion=22.3.3,hideGenerationTimestamp=true']);

  // Keep only TypeScript and normalize generator whitespace across platforms.
  const client = join(work, 'client');
  for (const file of readdirSync(output, { recursive: true })) {
    if (!file.endsWith('.ts')) continue;
    const source = readFileSync(join(output, file), 'utf8');
    mkdirSync(dirname(join(client, file)), { recursive: true });
    writeFileSync(join(client, file), source.replace(/[ \t]+$/gm, '').replaceAll('\r\n', '\n').trimEnd() + '\n');
  }

  if (mode === 'check') {
    run('git', ['diff', '--no-index', '--exit-code', target, client]);
  } else {
    mkdirSync(target, { recursive: true });
    run('rsync', ['-a', '--delete', client + '/', target + '/']);
  }
} finally {
  rmSync(work, { recursive: true, force: true });
}
