import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { renderWithProviders } from '../../../tests/renderWithProviders';
import * as api from './api';
import { UsersPage } from './UsersPage';

jest.mock('./api');
jest.mock('../auth/AuthContext', () => ({ useAuth: () => ({ user: { id: 1 } }) }));

const people = [
  { id: 1, firstName: 'Sara', lastName: 'Khan', email: 'sara@lotus.test', role: 'SpaAdmin', isActive: true },
  { id: 2, firstName: 'Ali', lastName: 'Raza', email: 'ali@lotus.test', role: 'Receptionist', isActive: true },
];

const show = () =>
  renderWithProviders(
    <MemoryRouter>
      <UsersPage />
    </MemoryRouter>,
  );

beforeEach(() => {
  jest.resetAllMocks();
  api.listUsers.mockResolvedValue({ items: people, totalCount: 2, pageSize: 20 });
});

test('offers no actions on your own account', async () => {
  show();

  const own = await screen.findByRole('row', { name: /sara@lotus.test/ });

  expect(within(own).queryByRole('button')).not.toBeInTheDocument();
});

test('asks for confirmation before deactivating someone', async () => {
  api.setUserStatus.mockResolvedValue();
  show();

  const row = await screen.findByRole('row', { name: /ali@lotus.test/ });
  await userEvent.click(within(row).getByRole('button', { name: 'Deactivate' }));
  expect(api.setUserStatus).not.toHaveBeenCalled();
  const dialog = await screen.findByRole('dialog');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Deactivate' }));

  expect(api.setUserStatus).toHaveBeenCalledWith(2, false);
});

test('shows the temporary password once after adding a person', async () => {
  api.createUser.mockResolvedValue({ user: people[1], temporaryPassword: 'Temp-Pass-1234567' });
  show();

  await userEvent.click(await screen.findByRole('button', { name: 'Add person' }));
  const dialog = await screen.findByRole('dialog');
  await userEvent.type(within(dialog).getByLabelText('First name'), 'Ali');
  await userEvent.type(within(dialog).getByLabelText('Last name'), 'Raza');
  await userEvent.type(within(dialog).getByLabelText('Email'), 'ali@lotus.test');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Add' }));

  expect(await screen.findByText('Temp-Pass-1234567')).toBeInTheDocument();
});
