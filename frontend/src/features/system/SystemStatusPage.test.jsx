import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { renderWithProviders } from '../../../tests/renderWithProviders';
import { fetchHealth } from './api';
import { SystemStatusPage } from './SystemStatusPage';

jest.mock('./api');

const healthy = { status: 'Healthy', checks: [{ name: 'database', status: 'Healthy' }] };

beforeEach(() => jest.resetAllMocks());

test('shows a loading state while the check is running', () => {
  fetchHealth.mockReturnValue(new Promise(() => {}));
  renderWithProviders(<SystemStatusPage />);

  expect(screen.getByLabelText('Checking system status')).toBeInTheDocument();
});

test('lists each dependency with its status', async () => {
  fetchHealth.mockResolvedValue(healthy);
  renderWithProviders(<SystemStatusPage />);

  expect(await screen.findByRole('row', { name: /database healthy/i })).toBeInTheDocument();
});

test('shows an error when the API is unreachable and retries on request', async () => {
  fetchHealth.mockRejectedValueOnce(new Error('Network Error')).mockResolvedValue(healthy);
  renderWithProviders(<SystemStatusPage />);

  expect(await screen.findByRole('alert')).toHaveTextContent('The API could not be reached');
  await userEvent.click(screen.getByRole('button', { name: 'Try again' }));

  expect(await screen.findByRole('row', { name: /database healthy/i })).toBeInTheDocument();
});
