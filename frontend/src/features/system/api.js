import { http } from '../../api/client';

export async function fetchHealth() {
  // 503 means "reachable but unhealthy"; its body still lists the failing check.
  const { data } = await http.get('/health/ready', {
    validateStatus: (status) => status === 200 || status === 503,
  });
  if (!Array.isArray(data?.checks)) throw new Error('Unexpected health response');
  return data;
}
