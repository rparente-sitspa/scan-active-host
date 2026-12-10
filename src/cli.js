#!/usr/bin/env node
import { parseArgs } from 'node:util';
import { expandCidr } from './cidr.js';
import { scanHosts } from './scan.js';

const { values, positionals } = parseArgs({
  allowPositionals: true,
  options: {
    port: { type: 'string', short: 'p', default: '80' },
    timeout: { type: 'string', short: 't', default: '1000' },
    concurrency: { type: 'string', short: 'c', default: '64' },
  },
});

const [cidr] = positionals;
if (!cidr) {
  console.error('Uso: scan-active-host <cidr> [--port 80] [--timeout 1000] [--concurrency 64]');
  process.exit(1);
}

try {
  const results = await scanHosts(expandCidr(cidr), {
    port: Number(values.port),
    timeout: Number(values.timeout),
    concurrency: Number(values.concurrency),
  });
  const active = results.filter((r) => r.active).map((r) => r.host);
  active.sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));
  for (const host of active) console.log(host);
  console.error(`${active.length}/${results.length} host attivi`);
} catch (err) {
  console.error(err.message);
  process.exit(1);
}
