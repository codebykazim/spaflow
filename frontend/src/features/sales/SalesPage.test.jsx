import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { renderWithProviders } from '../../../tests/renderWithProviders';
import { useAuth } from '../auth/AuthContext';
import * as api from './api';
import { SalesPage } from './SalesPage';

jest.mock('./api');
jest.mock('../auth/AuthContext');

const sale = { id: 4, receiptNumber: 'R-000004', guestName: 'Amna Shah', status: 'Paid', total: 1650, businessDate: '2027-01-11' };

const show = (role) => {
  useAuth.mockReturnValue({ user: { role } });
  renderWithProviders(
    <MemoryRouter>
      <SalesPage />
    </MemoryRouter>,
  );
};

beforeEach(() => {
  jest.resetAllMocks();
  api.listSales.mockResolvedValue({ items: [sale], totalCount: 1, pageSize: 20 });
});

test('only an admin can refund, after confirming', async () => {
  api.refundSale.mockResolvedValue();
  show('SpaAdmin');

  await userEvent.click(await screen.findByRole('button', { name: 'Refund' }));
  expect(api.refundSale).not.toHaveBeenCalled();
  await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Refund sale' }));

  expect(api.refundSale).toHaveBeenCalledWith(4);
});

test('a receptionist sees no refund button', async () => {
  show('Receptionist');

  await screen.findByRole('row', { name: /r-000004/i });

  expect(screen.queryByRole('button', { name: 'Refund' })).not.toBeInTheDocument();
});
