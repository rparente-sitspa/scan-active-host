import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import net from 'node:net';
import { probeHost, scanHosts } from '../src/scan.js';

let server;
let port;

before(async () => {
  server = net.createServer((socket) => socket.end());
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  port = server.address().port;
});

after(() => {
  server.close();
});

test('un host con la porta aperta è attivo', async () => {
  assert.deepEqual(await probeHost('127.0.0.1', { port }), { host: '127.0.0.1', active: true });
});

test('scanHosts restituisce un risultato per host', async () => {
  const results = await scanHosts(['127.0.0.1', '127.0.0.1'], { port, timeout: 500 });
  assert.equal(results.length, 2);
  assert.ok(results.every((r) => r.active));
});

test('un host che non risponde non è attivo', async () => {
  // 192.0.2.0/24 (TEST-NET-1) è riservato alla documentazione: non risponde mai
  const result = await probeHost('192.0.2.1', { port, timeout: 200 });
  assert.equal(result.active, false);
});
