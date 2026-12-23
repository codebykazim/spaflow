import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { renderWithProviders } from '../../../tests/renderWithProviders';
import { useAuth } from '../auth/AuthContext';
import * as api from './api';
import { DashboardPage } from './DashboardPage';
import { GlobalSearch } from './GlobalSearch';
import { Notifications } from './Notifications';
import { ReportsPage } from './ReportsPage';

jest.mock('./api');
jest.mock('../auth/AuthContext');

const show = (ui) => renderWithProviders(<MemoryRouter>{ui}</MemoryRouter>);

beforeEach(() => {
  jest.resetAllMocks();
  useAuth.mockReturnValue({ user: { role: 'SpaAdmin', firstName: 'Sara' } });
});

test('a therapist dashboard has no money or guest figures', async () => {
  api.getDashboard.mockResolvedValue({
    todayAppointments: 3,
    todayRevenue: null,
    monthRevenue: null,
    totalGuests: null,
    occupiedRooms: null,
    totalRooms: null,
    upcoming: [],
  });

  show(<DashboardPage />);

  expect(await screen.findByText('Appointments today')).toBeInTheDocument();
  expect(screen.queryByText(/revenue/i)).not.toBeInTheDocument();
  expect(screen.queryByText('Guests')).not.toBeInTheDocument();
});

test('reports give every chart a table of the same figures', async () => {
  api.getRevenue.mockResolvedValue([
    { period: '2026-11-01', amount: 1500 },
    { period: '2026-11-02', amount: -200 },
  ]);
  api.getByMethod.mockResolvedValue([{ method: 'Cash', amount: 1300 }]);
  api.getAppointmentFigures.mockResolvedValue({ total: 5, completed: 3, cancelled: 1, noShow: 1, cancellationRate: 0.2 });
  api.getPopularServices.mockResolvedValue([{ name: 'Swedish', bookings: 2 }]);
  api.getTherapistFigures.mockResolvedValue([]);

  show(<ReportsPage />);
  const revenue = await screen.findByRole('region', { name: 'Revenue' });
  await userEvent.click(await within(revenue).findByRole('button', { name: 'Show table' }));

  expect(within(revenue).getByRole('row', { name: '2026-11-02 -200.00' })).toBeInTheDocument();
  expect(screen.getByText('20%')).toBeInTheDocument();
});

test('search shows grouped results after two characters', async () => {
  api.search.mockResolvedValue({ guests: [{ id: 1, label: 'Amna Shah' }], therapists: [], services: [], sales: [] });
  show(<GlobalSearch />);

  await userEvent.type(screen.getByRole('textbox', { name: 'Search everything' }), 'am');

  expect(await screen.findByRole('link', { name: 'Amna Shah' })).toHaveAttribute('href', '/guests?search=Amna%20Shah');
  expect(api.search).not.toHaveBeenCalledWith('a');
});

test('opening notifications marks them as seen', async () => {
  api.getNotifications.mockResolvedValue({
    unread: 1,
    items: [{ id: 8, kind: 'booked', guestName: 'Amna Shah', date: '2026-11-02', startUtc: '2026-11-02T05:00:00Z' }],
  });
  api.markRead.mockResolvedValue();
  show(<Notifications />);

  await userEvent.click(await screen.findByRole('button', { name: 'Notifications, 1 unread' }));

  expect(await screen.findByText(/Amna Shah/)).toBeInTheDocument();
  expect(api.markRead.mock.calls[0][0]).toBe(8);
});
