import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { renderWithProviders } from '../../../tests/renderWithProviders';
import { WeeklyHours } from './WeeklyHours';

const value = {
  shifts: [{ dayOfWeek: 1, start: '09:00:00', end: '17:00:00' }],
  breaks: [],
};

test('sends the edited week with shifts and breaks separated', async () => {
  const onSave = jest.fn();
  renderWithProviders(<WeeklyHours value={value} canEdit onSave={onSave} />);

  await userEvent.click(screen.getByRole('button', { name: 'Add break' }));
  await userEvent.click(screen.getByRole('button', { name: 'Save hours' }));

  expect(onSave).toHaveBeenCalledWith({
    shifts: [{ dayOfWeek: 1, start: '09:00:00', end: '17:00:00' }],
    breaks: [{ dayOfWeek: 1, start: '13:00:00', end: '14:00:00' }],
  });
});

test('is read only for someone who cannot edit', () => {
  renderWithProviders(<WeeklyHours value={value} />);

  expect(screen.getByLabelText('Shift start')).toBeDisabled();
  expect(screen.queryByRole('button')).not.toBeInTheDocument();
});
