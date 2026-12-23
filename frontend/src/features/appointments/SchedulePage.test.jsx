import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { renderWithProviders } from '../../../tests/renderWithProviders';
import { useAuth } from '../auth/AuthContext';
import * as api from './api';
import { SchedulePage } from './SchedulePage';

jest.mock('./api');
jest.mock('../auth/AuthContext');

const appointment = (over) => ({
  id: 1, guestName: 'Amna Shah', serviceName: 'Swedish', therapistName: 'Hina K', roomName: 'Room 1',
  date: '2026-01-12', startTime: '10:00:00', endTime: '11:00:00', status: 'Confirmed', rowVersion: 'v1', serviceId: 3,
  ...over,
});

const show = (role = 'Receptionist') => {
  useAuth.mockReturnValue({ user: { role } });
  return renderWithProviders(
    <MemoryRouter initialEntries={['/schedule?date=2026-01-12']}>
      <SchedulePage />
    </MemoryRouter>,
  );
};

beforeEach(() => {
  jest.resetAllMocks();
  api.listAppointments.mockResolvedValue({ items: [appointment()], totalCount: 1 });
});

test('shows the day and offers the next steps for the status', async () => {
  show();

  const row = await screen.findByRole('row', { name: /10:00.*amna shah/i });

  expect(api.listAppointments).toHaveBeenCalledWith({ from: '2026-01-12', to: '2026-01-12', pageSize: 200 });
  expect(within(row).getByRole('button', { name: 'Check in' })).toBeInTheDocument();
  expect(within(row).getByRole('button', { name: 'Reschedule' })).toBeInTheDocument();
});

test('a therapist gets only start and complete, and cannot book', async () => {
  api.listAppointments.mockResolvedValue({ items: [appointment({ status: 'CheckedIn' })], totalCount: 1 });
  show('Therapist');

  const row = await screen.findByRole('row', { name: /amna shah/i });

  expect(within(row).getAllByRole('button').map((b) => b.textContent)).toEqual(['Start']);
  expect(screen.queryByRole('button', { name: 'Book appointment' })).not.toBeInTheDocument();
});

test('cancelling needs confirmation', async () => {
  api.changeStatus.mockResolvedValue();
  show();

  await userEvent.click(await screen.findByRole('button', { name: 'Cancel' }));
  expect(api.changeStatus).not.toHaveBeenCalled();
  await userEvent.click(await screen.findByRole('button', { name: 'Cancel appointment' }));

  expect(api.changeStatus).toHaveBeenCalledWith(1, { status: 'Cancelled', rowVersion: 'v1' });
});

test('books a free time with the chosen guest and service', async () => {
  api.findGuests.mockResolvedValue([{ id: 5, name: 'Amna Shah' }]);
  api.listServices.mockResolvedValue([{ id: 3, name: 'Swedish' }]);
  api.listTherapists.mockResolvedValue([{ id: 4, name: 'Hina K' }]);
  api.listRooms.mockResolvedValue([{ id: 2, name: 'Room 1' }]);
  api.listSlots.mockResolvedValue([{ therapistId: 4, startUtc: '2026-01-12T05:00:00Z', startTime: '10:00:00', roomIds: [2] }]);
  api.book.mockResolvedValue({ id: 9, guestOverlap: true });
  show();

  await userEvent.click(await screen.findByRole('button', { name: 'Book appointment' }));
  const dialog = await screen.findByRole('dialog');
  await within(dialog).findByRole('option', { name: 'Amna Shah' });
  await userEvent.selectOptions(within(dialog).getByRole('combobox', { name: 'Guest' }), '5');
  await userEvent.selectOptions(within(dialog).getByRole('combobox', { name: 'Service' }), '3');
  await userEvent.click(await within(dialog).findByRole('button', { name: '10:00 · Hina K' }));
  await userEvent.click(within(dialog).getByRole('button', { name: 'Confirm booking' }));

  expect(api.book).toHaveBeenCalledWith({
    guestId: 5, serviceId: 3, therapistId: 4, roomId: 2, startUtc: '2026-01-12T05:00:00Z', notes: null,
  });
  expect(await screen.findByText(/already has another appointment/)).toBeInTheDocument();
});

test('a guest cannot be checked in before the day', async () => {
  api.listAppointments.mockResolvedValue({ items: [appointment({ date: '2099-01-12' })], totalCount: 1 });
  show();

  const row = await screen.findByRole('row', { name: /amna shah/i });

  expect(within(row).queryByRole('button', { name: 'Check in' })).not.toBeInTheDocument();
  expect(within(row).getByRole('button', { name: 'Reschedule' })).toBeInTheDocument();
});

test('a paid appointment cannot be billed again or cancelled', async () => {
  api.listAppointments.mockResolvedValue({ items: [appointment({ isPaid: true })], totalCount: 1 });
  show();

  const row = await screen.findByRole('row', { name: /amna shah/i });

  expect(within(row).getByText('Paid')).toBeInTheDocument();
  expect(within(row).queryByRole('link', { name: 'Bill' })).not.toBeInTheDocument();
  expect(within(row).queryByRole('button', { name: 'Cancel' })).not.toBeInTheDocument();
});
