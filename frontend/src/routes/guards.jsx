import { Center, Loader } from '@mantine/core';
import { Navigate, Outlet, useLocation } from 'react-router';
import { useAuth } from '../features/auth/AuthContext';
import { homeFor } from './roles';

// These guards only shape the screens. The API enforces access on every request.
export function RequireAuth() {
  const { user } = useAuth();
  const { pathname } = useLocation();

  if (user === undefined) {
    return (
      <Center mih="100vh">
        <Loader aria-label="Loading" />
      </Center>
    );
  }
  if (!user) return <Navigate to="/login" replace />;
  if (user.mustChangePassword && pathname !== '/password') return <Navigate to="/password" replace />;
  return <Outlet />;
}

export function RequireRole({ roles }) {
  const { user } = useAuth();
  return roles.includes(user.role) ? <Outlet /> : <Navigate to={homeFor(user)} replace />;
}

export function Home() {
  return <Navigate to={homeFor(useAuth().user)} replace />;
}
