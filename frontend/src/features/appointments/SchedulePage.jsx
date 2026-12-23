import { Alert, Badge, Button, Group, Modal, Stack, Table, Text, TextInput, Title } from '@mantine/core';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { errorMessage } from '../../api/client';
import { ListState } from '../../components/ListState';
import { useAuth } from '../auth/AuthContext';
import * as api from './api';
import { BookingForm } from './BookingForm';
import { SlotPicker } from './SlotPicker';
import { actionsFor, STATUS } from './status';

// The browser's own date, not UTC, which can be a day off.
const today = () => new Date().toLocaleDateString('en-CA');

const shift = (date, days) => {
  const next = new Date(`${date}T00:00:00Z`);
  next.setUTCDate(next.getUTCDate() + days);
  return next.toISOString().slice(0, 10);
};

function RescheduleForm({ appointment, onDone }) {
  const [slot, setSlot] = useState(null);
  const move = useMutation({
    mutationFn: () => api.reschedule(appointment.id, { ...slot, rowVersion: appointment.rowVersion }),
    onSuccess: onDone,
  });

  return (
    <Stack>
      {move.isError && <Alert color="red">{errorMessage(move.error)}</Alert>}
      <SlotPicker
        serviceId={appointment.serviceId}
        initialDate={appointment.date}
        ignoreAppointmentId={appointment.id}
        value={slot}
        onChange={setSlot}
      />
      <Button disabled={!slot} loading={move.isPending} onClick={() => move.mutate()}>
        Move appointment
      </Button>
    </Stack>
  );
}

export function SchedulePage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const [params, setParams] = useSearchParams();
  const date = params.get('date') || today();
  // Applied at once: a delayed update let "Book appointment" open on the previous date.
  const setDate = (next) => setParams({ date: next }, { flushSync: true });
  const [booking, setBooking] = useState(false);
  const [moving, setMoving] = useState(null);
  const [cancelling, setCancelling] = useState(null);
  const [notice, setNotice] = useState(null);

  const list = useQuery({
    queryKey: ['appointments', date],
    queryFn: () => api.listAppointments({ from: date, to: date, pageSize: 200 }),
  });
  const refresh = () => {
    queryClient.invalidateQueries({ queryKey: ['appointments'] });
    queryClient.invalidateQueries({ queryKey: ['slots'] });
  };
  const status = useMutation({
    mutationFn: ({ appointment, to }) =>
      api.changeStatus(appointment.id, { status: to, rowVersion: appointment.rowVersion }),
    onSuccess: () => setCancelling(null),
    // Refresh either way: a failure often means the row is out of date.
    onSettled: refresh,
  });

  return (
    <Stack>
      <Group justify="space-between">
        <Title order={1} size="h3">
          Schedule
        </Title>
        {user.role !== 'Therapist' && <Button onClick={() => setBooking(true)}>Book appointment</Button>}
      </Group>
      <Group gap="xs">
        <Button variant="default" onClick={() => setDate(shift(date, -1))}>
          Previous day
        </Button>
        <TextInput type="date" aria-label="Schedule date" value={date} onChange={(e) => e.currentTarget.value && setDate(e.currentTarget.value)} />
        <Button variant="default" onClick={() => setDate(shift(date, 1))}>
          Next day
        </Button>
      </Group>
      {notice && (
        <Alert color="yellow" withCloseButton onClose={() => setNotice(null)} closeButtonLabel="Dismiss">
          {notice}
        </Alert>
      )}
      {status.isError && <Alert color="red">{errorMessage(status.error)}</Alert>}

      <ListState query={list} empty="No appointments on this day.">
        <Table.ScrollContainer minWidth={760}>
          <Table bg="white" withTableBorder verticalSpacing="sm">
            <Table.Thead>
              <Table.Tr>
                {['Time', 'Guest', 'Service', 'Therapist', 'Room', 'Status', ''].map((header) => (
                  <Table.Th key={header}>{header}</Table.Th>
                ))}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {list.data?.items.map((a) => {
                const actions = actionsFor(a, user.role);
                return (
                  <Table.Tr key={a.id}>
                    <Table.Td>
                      {a.startTime.slice(0, 5)}–{a.endTime.slice(0, 5)}
                    </Table.Td>
                    <Table.Td>
                      {a.guestName}
                      {a.guestPreferences && (
                        <Text size="xs" c="dimmed">
                          {a.guestPreferences}
                        </Text>
                      )}
                    </Table.Td>
                    <Table.Td>{a.serviceName}</Table.Td>
                    <Table.Td>{a.therapistName}</Table.Td>
                    <Table.Td>{a.roomName}</Table.Td>
                    <Table.Td>
                      <Group gap={4} wrap="nowrap">
                        <Badge color={STATUS[a.status].color}>{STATUS[a.status].label}</Badge>
                        {a.isPaid && <Badge variant="outline">Paid</Badge>}
                      </Group>
                    </Table.Td>
                    <Table.Td>
                      <Group gap="xs" justify="flex-end" wrap="nowrap">
                        {actions.steps.map(({ to, label }) => (
                          <Button key={to} size="xs" onClick={() => status.mutate({ appointment: a, to })}>
                            {label}
                          </Button>
                        ))}
                        {user.role !== 'Therapist' && !a.isPaid && !['Cancelled', 'NoShow'].includes(a.status) && (
                          <Button size="xs" variant="default" component={Link} to={`/checkout?appointment=${a.id}`}>
                            Bill
                          </Button>
                        )}
                        {actions.canReschedule && (
                          <Button size="xs" variant="default" onClick={() => setMoving(a)}>
                            Reschedule
                          </Button>
                        )}
                        {actions.canMarkNoShow && (
                          <Button size="xs" variant="default" onClick={() => status.mutate({ appointment: a, to: 'NoShow' })}>
                            No-show
                          </Button>
                        )}
                        {actions.canCancel && (
                          <Button size="xs" variant="light" color="red" onClick={() => setCancelling(a)}>
                            Cancel
                          </Button>
                        )}
                      </Group>
                    </Table.Td>
                  </Table.Tr>
                );
              })}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      </ListState>

      <Modal opened={booking} onClose={() => setBooking(false)} title="Book appointment" size="lg">
        {booking && (
          <BookingForm
            date={date}
            onBooked={({ guestOverlap }) => {
              setBooking(false);
              setNotice(guestOverlap ? 'Booked. Note: this guest already has another appointment at that time.' : null);
              refresh();
            }}
          />
        )}
      </Modal>
      <Modal opened={!!moving} onClose={() => setMoving(null)} title="Reschedule" size="lg">
        {moving && (
          <RescheduleForm
            appointment={moving}
            onDone={() => {
              setMoving(null);
              refresh();
            }}
          />
        )}
      </Modal>
      <Modal opened={!!cancelling} onClose={() => setCancelling(null)} title="Cancel appointment">
        <Stack>
          <Text size="sm">
            Cancel {cancelling?.guestName} at {cancelling?.startTime.slice(0, 5)}?
          </Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setCancelling(null)}>
              Keep it
            </Button>
            <Button color="red" loading={status.isPending} onClick={() => status.mutate({ appointment: cancelling, to: 'Cancelled' })}>
              Cancel appointment
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
