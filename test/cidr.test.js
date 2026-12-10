import { test } from 'node:test';
import assert from 'node:assert/strict';
import { expandCidr, ipToInt, intToIp } from '../src/cidr.js';

test('converte un IP in intero e ritorno', () => {
  assert.equal(intToIp(ipToInt('192.168.1.10')), '192.168.1.10');
});

test('una /30 contiene due host', () => {
  assert.deepEqual(expandCidr('10.0.0.0/30'), ['10.0.0.1', '10.0.0.2']);
});

test('una /24 esclude rete e broadcast', () => {
  const hosts = expandCidr('192.168.1.77/24');
  assert.equal(hosts.length, 254);
  assert.equal(hosts[0], '192.168.1.1');
  assert.equal(hosts.at(-1), '192.168.1.254');
});

test('un IP senza prefisso è un solo host', () => {
  assert.deepEqual(expandCidr('10.1.2.3'), ['10.1.2.3']);
});

test('rifiuta indirizzi e prefissi non validi', () => {
  assert.throws(() => expandCidr('300.1.1.1/24'), /non valido/);
  assert.throws(() => expandCidr('10.0.0.0/33'), /Prefisso non valido/);
});

test('rifiuta reti troppo grandi', () => {
  assert.throws(() => expandCidr('10.0.0.0/8'), /Troppi host/);
});
