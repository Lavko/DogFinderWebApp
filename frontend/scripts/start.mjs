import { existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const args = process.argv.slice(2);
const selectsConfiguration = args.some(arg =>
  arg === '-c' || arg.startsWith('-c=') ||
  arg === '--configuration' || arg.startsWith('--configuration='),
);
const licenseFile = new URL('../prime-license.local.ts', import.meta.url);

if (!selectsConfiguration && existsSync(licenseFile)) {
  args.unshift('--configuration', 'local');
}

const cli = new URL('../node_modules/@angular/cli/bin/ng.js', import.meta.url);
process.argv = [process.execPath, fileURLToPath(cli), 'serve', ...args];
await import(cli.href);
