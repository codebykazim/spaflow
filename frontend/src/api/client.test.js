import { http, refreshSession, setAccessToken } from './client';

// A stand-in for the network, so the real interceptors run.
function fakeServer(handler) {
  const calls = [];
  http.defaults.adapter = async (config) => {
    calls.push(config.url);
    const { status, data } = handler(config);
    const response = { status, data, headers: {}, config };
    if (status >= 400) throw Object.assign(new Error('HTTP error'), { config, response });
    return response;
  };
  return calls;
}

afterEach(() => setAccessToken(null));

test('several expired requests share one refresh and are retried', async () => {
  setAccessToken('old');
  const calls = fakeServer((config) => {
    if (config.url === '/api/auth/refresh') return { status: 200, data: { accessToken: 'new' } };
    return config.headers.Authorization === 'Bearer new'
      ? { status: 200, data: 'ok' }
      : { status: 401 };
  });

  const results = await Promise.all([http.get('/api/a'), http.get('/api/b')]);

  expect(results.map((r) => r.data)).toEqual(['ok', 'ok']);
  expect(calls.filter((url) => url === '/api/auth/refresh')).toHaveLength(1);
});

test('a refused refresh leaves the original 401', async () => {
  fakeServer(() => ({ status: 401 }));

  await expect(http.get('/api/a')).rejects.toMatchObject({ response: { status: 401 } });
  await expect(refreshSession()).rejects.toBeDefined();
});

test('a wrong password does not trigger a refresh', async () => {
  const calls = fakeServer(() => ({ status: 401 }));

  await expect(http.post('/api/auth/login', {})).rejects.toBeDefined();

  expect(calls).toEqual(['/api/auth/login']);
});
