import axios from 'axios';

// Same origin in every environment: Vite proxies in development, nginx in production.
export const http = axios.create({ timeout: 10000 });

// Held in memory only, so scripts cannot read it from storage after a reload.
let accessToken = null;
let pendingRefresh = null;
let onSessionLost = () => {};

export const setAccessToken = (token) => {
  accessToken = token;
};

export const setSessionLostHandler = (handler) => {
  onSessionLost = handler;
};

// Tabs share one refresh cookie, so they take turns using it where the browser supports locks.
const withLock = (task) =>
  globalThis.navigator?.locks ? navigator.locks.request('spaflow-refresh', task) : task();

/** Exchanges the refresh cookie for a new session. Concurrent callers share one request. */
export function refreshSession() {
  pendingRefresh ??= withLock(() => http.post('/api/auth/refresh'))
    .then(({ data }) => {
      accessToken = data.accessToken;
      return data;
    })
    .finally(() => {
      pendingRefresh = null;
    });
  return pendingRefresh;
}

const SIGN_IN_PATHS = ['/api/auth/login', '/api/auth/refresh', '/api/auth/logout'];

http.interceptors.request.use((config) => {
  if (accessToken) config.headers.Authorization = `Bearer ${accessToken}`;
  return config;
});

http.interceptors.response.use(undefined, async (error) => {
  const { config, response } = error;
  if (response?.status !== 401 || config.retried || SIGN_IN_PATHS.includes(config.url)) throw error;

  try {
    await refreshSession();
  } catch {
    accessToken = null;
    onSessionLost();
    throw error;
  }
  return http({ ...config, retried: true });
});

/** The message the API chose to show, or a general one. */
export const errorMessage = (error) =>
  Object.values(error?.response?.data?.errors ?? {}).flat()[0] ??
  error?.response?.data?.title ??
  'Something went wrong. Please try again.';
