import net from 'node:net';

// Un host è attivo se risponde sulla porta: connessione accettata
// oppure rifiutata (ECONNREFUSED significa che l'host ha risposto).
export function probeHost(host, { port = 80, timeout = 1000 } = {}) {
  return new Promise((resolve) => {
    const socket = new net.Socket();
    const done = (active) => {
      socket.destroy();
      resolve({ host, active });
    };

    socket.setTimeout(timeout);
    socket.once('connect', () => done(true));
    socket.once('timeout', () => done(false));
    socket.once('error', (err) => done(err.code === 'ECONNREFUSED'));
    socket.connect(port, host);
  });
}

export async function scanHosts(hosts, { concurrency = 64, ...options } = {}) {
  const results = [];
  let next = 0;

  async function worker() {
    while (next < hosts.length) {
      const host = hosts[next++];
      results.push(await probeHost(host, options));
    }
  }

  await Promise.all(Array.from({ length: Math.min(concurrency, hosts.length) }, worker));
  return results;
}
