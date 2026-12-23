import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { z } from 'zod';
import { renderWithProviders } from '../../tests/renderWithProviders';
import { ResourcePage } from './ResourcePage';

const api = {
  list: jest.fn(),
  get: jest.fn(),
  create: jest.fn(),
  update: jest.fn(),
  remove: jest.fn(),
};

const show = (props) =>
  renderWithProviders(
    <MemoryRouter>
      <ResourcePage
        title="Things"
        singular="thing"
        resource="things"
        api={api}
        columns={[{ header: 'Name', render: (row) => row.name }]}
        fields={[{ name: 'name', label: 'Name' }]}
        schema={z.object({ name: z.string().min(1, 'Required') })}
        canEdit
        {...props}
      />
    </MemoryRouter>,
  );

beforeEach(() => {
  jest.resetAllMocks();
  api.list.mockResolvedValue({ items: [{ id: 7, name: 'Lamp' }], totalCount: 1, pageSize: 20 });
});

test('validates before creating', async () => {
  show();

  await userEvent.click(screen.getByRole('button', { name: 'Add thing' }));
  const dialog = await screen.findByRole('dialog');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Save' }));

  expect(await within(dialog).findByText('Required')).toBeInTheDocument();
  expect(api.create).not.toHaveBeenCalled();
});

test('edits with the current values loaded', async () => {
  api.get.mockResolvedValue({ id: 7, name: 'Lamp' });
  api.update.mockResolvedValue();
  show();

  await userEvent.click(await screen.findByRole('button', { name: 'Edit' }));
  const input = await screen.findByRole('textbox', { name: 'Name' });
  expect(input).toHaveValue('Lamp');
  await userEvent.clear(input);
  await userEvent.type(input, 'Chair');
  await userEvent.click(screen.getByRole('button', { name: 'Save' }));

  expect(api.update).toHaveBeenCalledWith(7, { name: 'Chair' });
});

test('deletes only after confirmation and shows why it failed', async () => {
  api.remove.mockRejectedValue({ response: { data: { title: 'It is in use.' } } });
  show();

  await userEvent.click(await screen.findByRole('button', { name: 'Delete' }));
  expect(api.remove).not.toHaveBeenCalled();
  const dialog = await screen.findByRole('dialog');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Delete' }));

  expect(await within(dialog).findByRole('alert')).toHaveTextContent('It is in use.');
});

test('offers no changes to a reader', async () => {
  show({ canEdit: false });

  await screen.findByRole('row', { name: /lamp/i });

  expect(screen.queryByRole('button', { name: /add|edit|delete/i })).not.toBeInTheDocument();
});
