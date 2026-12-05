// Guard for the hint-server image: run.py starts node from this folder, so a module missing from the
// Containerfile only shows up after a release (the container exits with ERR_MODULE_NOT_FOUND).
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));

test('the Containerfile copies every local module that server.mjs imports', () => {
  const server = readFileSync(join(here, 'server.mjs'), 'utf8');
  const imports = [...server.matchAll(/from\s+['"]\.\/([^'"]+)['"]/g)].map((m) => m[1]);
  const copied = readFileSync(join(here, 'Containerfile'), 'utf8')
    .split(/\r?\n/).filter((line) => /^COPY\s/.test(line))
    .flatMap((line) => line.trim().split(/\s+/).slice(1, -1));
  assert.ok(imports.length > 0, 'server.mjs has local imports');
  for (const file of imports) assert.ok(copied.includes(file), `Containerfile COPY is missing ${file}`);
});
