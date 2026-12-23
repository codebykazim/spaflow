import { useQueryClient } from '@tanstack/react-query';
import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { setSessionLostHandler } from '../../api/client';
import * as api from './api';

const AuthContext = createContext(null);

export const useAuth = () => useContext(AuthContext);

export function AuthProvider({ children }) {
  const queryClient = useQueryClient();
  // undefined while the session is being restored, null when signed out.
  const [user, setUser] = useState(undefined);

  // Cached data belongs to one account and must not survive into the next.
  const clear = useCallback(() => {
    queryClient.clear();
    setUser(null);
  }, [queryClient]);

  useEffect(() => {
    setSessionLostHandler(clear);
    api.restoreSession().then(setUser);
  }, [clear]);

  const value = useMemo(
    () => ({
      user,
      async signIn(credentials) {
        const signedIn = await api.login(credentials);
        queryClient.clear();
        setUser(signedIn);
      },
      async signOut() {
        await api.logout();
        clear();
      },
    }),
    [user, queryClient, clear],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
