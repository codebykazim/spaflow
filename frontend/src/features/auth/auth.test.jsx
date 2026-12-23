import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { renderWithProviders } from '../../../tests/renderWithProviders';
import { routes } from '../../routes/routes';
import * as api from './api';
import { AuthProvider } from './AuthContext';

jest.mock('./api');
jest.mock('../appointments/api', () => ({ listAppointments: () => Promise.resolve({ items: [] }) }));
jest.mock('../users/api');
jest.mock('../insights/api', () => ({
  getDashboard: () => Promise.resolve({ todayAppointments: 0, todayRevenue: 0, monthRevenue: 0, totalGuests: 0, occupiedRooms: 0, totalRooms: 0, upcoming: [] }),
  getNotifications: () => Promise.resolve({ unread: 0, items: [] }),
  search: () => Promise.resolve({}),
}));
jest.mock('../../api/resource', () => ({
  resourceApi: () => ({ list: () => Promise.resolve({ items: [], totalCount: 0, pageSize: 20 }) }),
}));

const admin = { email: 'admin@lotus.test', firstName: 'Sara', role: 'SpaAdmin', tenantName: 'Lotus Spa' };

function open(path) {
  const router = createMemoryRouter(routes, { initialEntries: [path] });
  renderWithProviders(
    <AuthProvider>
      <RouterProvider router={router} />
    </AuthProvider>,
  );
  return router;
}

beforeEach(() => {
  jest.resetAllMocks();
  api.restoreSession.mockResolvedValue(null);
  require('../users/api').listUsers.mockResolvedValue({ items: [], totalCount: 0, pageSize: 20 });
});

test('a signed-out visitor is sent to the sign-in page', async () => {
  const router = open('/users');

  expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeInTheDocument();
  expect(router.state.location.pathname).toBe('/login');
});

test('validates the form before calling the API', async () => {
  open('/login');

  await userEvent.click(await screen.findByRole('button', { name: 'Sign in' }));

  expect(await screen.findByText('Enter your email address')).toBeInTheDocument();
  expect(api.login).not.toHaveBeenCalled();
});

test('shows the server message when sign-in fails', async () => {
  api.login.mockRejectedValue({ response: { data: { title: 'The email or password is not correct.' } } });
  open('/login');

  await userEvent.type(await screen.findByLabelText('Email'), 'admin@lotus.test');
  await userEvent.type(screen.getByLabelText('Password'), 'wrong');
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

  expect(await screen.findByRole('alert')).toHaveTextContent('not correct');
});

test('a spa admin lands on the dashboard and sees only their own sections', async () => {
  api.login.mockResolvedValue(admin);
  open('/login');

  await userEvent.type(await screen.findByLabelText('Email'), admin.email);
  await userEvent.type(screen.getByLabelText('Password'), 'Correct-Horse-Battery-1');
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

  expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: 'Staff' })).toBeInTheDocument();
  expect(screen.queryByRole('link', { name: 'Spas' })).not.toBeInTheDocument();
});

test('a role cannot open a page meant for another role', async () => {
  api.restoreSession.mockResolvedValue({ ...admin, role: 'Receptionist' });
  const router = open('/users');

  expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument();
  expect(router.state.location.pathname).toBe('/dashboard');
});

test('a temporary password forces the change-password page', async () => {
  api.restoreSession.mockResolvedValue({ ...admin, mustChangePassword: true });
  const router = open('/users');

  expect(await screen.findByRole('heading', { name: 'Change password' })).toBeInTheDocument();
  expect(router.state.location.pathname).toBe('/password');
});
