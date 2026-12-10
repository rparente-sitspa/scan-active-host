// Espande una notazione CIDR IPv4 (es. 192.168.1.0/24) nell'elenco degli host.
// Per prefissi fino a /30 esclude indirizzo di rete e broadcast.

export const MAX_HOSTS = 65534; // /16: oltre si rifiuta per evitare scansioni accidentali

export function ipToInt(ip) {
  const parts = ip.split('.');
  if (parts.length !== 4) throw new Error(`Indirizzo IPv4 non valido: ${ip}`);
  return parts.reduce((acc, part) => {
    if (!/^\d{1,3}$/.test(part) || Number(part) > 255) {
      throw new Error(`Indirizzo IPv4 non valido: ${ip}`);
    }
    return acc * 256 + Number(part);
  }, 0);
}

export function intToIp(n) {
  return [24, 16, 8, 0].map((shift) => Math.floor(n / 2 ** shift) % 256).join('.');
}

export function expandCidr(cidr) {
  const [ip, prefixText = '32'] = cidr.split('/');
  const prefix = Number(prefixText);
  if (!Number.isInteger(prefix) || prefix < 0 || prefix > 32) {
    throw new Error(`Prefisso non valido: ${cidr}`);
  }

  const size = 2 ** (32 - prefix);
  const network = Math.floor(ipToInt(ip) / size) * size;
  const first = prefix <= 30 ? network + 1 : network;
  const last = prefix <= 30 ? network + size - 2 : network + size - 1;
  const count = last - first + 1;

  if (count > MAX_HOSTS) {
    throw new Error(`Troppi host (${count}): il massimo è ${MAX_HOSTS}`);
  }

  return Array.from({ length: count }, (_, i) => intToIp(first + i));
}
