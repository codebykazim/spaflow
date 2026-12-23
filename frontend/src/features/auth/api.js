import { http, refreshSession, setAccessToken } from '../../api/client';

export async function login(credentials) {
  const { data } = await http.post('/api/auth/login', credentials);
  setAccessToken(data.accessToken);
  return data.user;
}

/** The signed-in user after a page reload, or null. */
export async function restoreSession() {
  try {
    return (await refreshSession()).user;
  } catch {
    return null;
  }
}

export async function logout() {
  await http.post('/api/auth/logout');
  setAccessToken(null);
}

export const changePassword = (values) => http.put('/api/auth/password', values);
