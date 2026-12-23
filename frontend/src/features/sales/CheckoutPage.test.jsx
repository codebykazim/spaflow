import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { renderWithProviders } from '../../../tests/renderWithProviders';
import * as api from './api';
import { CheckoutPage } from './CheckoutPage';

jest.mock('./api');

const quote = {
  items: [{ description: 'Swedish', quantity: 1, unitPrice: 1500, discountAmount: 0, taxAmount: 150, lineTotal: 1500 }],
  subtotal: 1500,
  discountTotal: 0,
  taxTotal: 150,
  total: 1650,
};
const receipt = { ...quote, id: 9, receiptNumber: 'R-000001', status: 'Paid', businessDate: '2027-01-11', method: 'Cash' };

beforeEach(() => {
  jest.resetAllMocks();
  api.findGuests.mockResolvedValue([]);
  api.listServices.mockResolvedValue([{ id: 3, name: 'Swedish' }]);
  api.listPackages.mockResolvedValue([]);
  api.listPlans.mockResolvedValue([]);
  api.quoteSale.mockResolvedValue(quote);
  api.createSale.mockResolvedValue({ id: 9 });
});

async function addService() {
  renderWithProviders(
    <MemoryRouter initialEntries={['/checkout']}>
      <CheckoutPage />
    </MemoryRouter>,
  );
  await screen.findByRole('option', { name: 'Swedish' });
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Item' }), '3');
  await userEvent.click(screen.getByRole('button', { name: 'Add to sale' }));
}

test('shows the totals the server calculated and sends no prices', async () => {
  await addService();

  expect(await screen.findByRole('button', { name: 'Take payment of 1650.00' })).toBeInTheDocument();
  expect(api.quoteSale).toHaveBeenLastCalledWith({
    guestId: null,
    discount: 0,
    items: [{ type: 'Service', id: 3, quantity: 1, appointmentId: null, packagePurchaseId: null }],
  });
});

test('a retried payment reuses the same sale and idempotency key', async () => {
  api.paySale.mockRejectedValueOnce(new Error('Network Error')).mockResolvedValue(receipt);
  await addService();
  const pay = await screen.findByRole('button', { name: 'Take payment of 1650.00' });

  await userEvent.click(pay);
  expect(await screen.findByRole('alert')).toBeInTheDocument();
  await userEvent.click(pay);

  const dialog = await screen.findByRole('dialog');
  expect(within(dialog).getByText(/R-000001/)).toBeInTheDocument();
  expect(api.createSale).toHaveBeenCalledTimes(1);
  const [first, second] = api.paySale.mock.calls;
  expect(second).toEqual(first);
  expect(first[2]).toEqual(expect.any(String));
});
