export const STATUS = {
  Pending: { label: 'Pending', color: 'yellow' },
  Confirmed: { label: 'Confirmed', color: 'blue' },
  CheckedIn: { label: 'Checked in', color: 'violet' },
  InProgress: { label: 'In progress', color: 'indigo' },
  Completed: { label: 'Completed', color: 'teal' },
  Cancelled: { label: 'Cancelled', color: 'gray' },
  NoShow: { label: 'No-show', color: 'red' },
};

// The API enforces these; the screen only offers what can succeed.
const STEPS = {
  Pending: ['Confirmed'],
  Confirmed: ['CheckedIn'],
  CheckedIn: ['InProgress'],
  InProgress: ['Completed'],
};
const LABELS = { Confirmed: 'Confirm', CheckedIn: 'Check in', InProgress: 'Start', Completed: 'Complete' };

// The browser's date is a guide for what to offer; the server decides using the spa's.
const today = () => new Date().toLocaleDateString('en-CA');

export function actionsFor(appointment, role) {
  const therapist = role === 'Therapist';
  const steps = (STEPS[appointment.status] ?? [])
    .filter((to) => !therapist || to === 'InProgress' || to === 'Completed')
    .filter((to) => to !== 'CheckedIn' || appointment.date <= today())
    .map((to) => ({ to, label: LABELS[to] }));
  const open = appointment.status === 'Pending' || appointment.status === 'Confirmed';

  return {
    steps,
    canReschedule: !therapist && open,
    canCancel: !therapist && !appointment.isPaid && (open || appointment.status === 'CheckedIn'),
    canMarkNoShow: !therapist && !appointment.isPaid && open && new Date(appointment.startUtc) < new Date(),
  };
}
