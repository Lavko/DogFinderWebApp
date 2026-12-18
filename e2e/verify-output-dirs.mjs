import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { isAbsolute, relative, sep } from 'node:path';
import { test } from 'node:test';

function outputDirs(config) {
  const report = execFileSync(process.execPath, [
    'node_modules/@playwright/test/cli.js', 'test', '--config', config, '--list', '--reporter=json',
  ], {
    cwd: new URL('.', import.meta.url),
    env: {
      ...process.env,
      DOGFINDER_E2E_FRONTEND: 'http://127.0.0.1:4205',
      DOGFINDER_E2E_API: 'http://127.0.0.1:5255',
    },
    encoding: 'utf8',
  });
  return new Set(JSON.parse(report).config.projects.map(project => project.outputDir));
}

function contains(parent, child) {
  const path = relative(parent, child);
  return path === '' || (!isAbsolute(path) && path !== '..' && !path.startsWith(`..${sep}`));
}

test('Playwright suites cannot clear each other’s results', () => {
  const mockDirs = outputDirs('playwright.config.ts');
  const integratedDirs = outputDirs('playwright.integrated.config.ts');
  assert.ok(mockDirs.size > 0 && integratedDirs.size > 0);
  for (const mock of mockDirs) {
    for (const integrated of integratedDirs) {
      assert.ok(!contains(mock, integrated) && !contains(integrated, mock),
        `Playwright output directories overlap: ${mock} and ${integrated}`);
    }
  }
});
