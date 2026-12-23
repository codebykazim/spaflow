import { Alert, Button, Group, Loader, NativeSelect, Stack, Text, TextInput } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { errorMessage } from '../../api/client';
import * as api from './api';

/** Chooses a date, then one of the free times. Reports {startUtc, therapistId, roomId} or null. */
export function SlotPicker({ serviceId, initialDate, ignoreAppointmentId, value, onChange }) {
  const [date, setDate] = useState(initialDate);
  const [therapistId, setTherapistId] = useState('');
  const therapists = useQuery({ queryKey: ['options', 'therapists'], queryFn: api.listTherapists });
  const rooms = useQuery({ queryKey: ['options', 'rooms'], queryFn: api.listRooms });
  const slots = useQuery({
    queryKey: ['slots', serviceId, date, therapistId, ignoreAppointmentId],
    queryFn: () =>
      api.listSlots({ serviceId, date, therapistId: therapistId || undefined, ignoreAppointmentId }),
    enabled: !!serviceId && !!date,
    staleTime: 0,
  });
  const nameOf = (list, id) => list?.find((item) => item.id === id)?.name ?? `#${id}`;
  const chosen = slots.data?.find((s) => s.startUtc === value?.startUtc && s.therapistId === value?.therapistId);

  return (
    <Stack gap="sm">
      <Group grow>
        <TextInput
          type="date"
          label="Date"
          value={date}
          onChange={(e) => {
            setDate(e.currentTarget.value);
            onChange(null);
          }}
        />
        <NativeSelect
          label="Therapist"
          value={therapistId}
          onChange={(e) => {
            setTherapistId(e.currentTarget.value);
            onChange(null);
          }}
          data={[
            { value: '', label: 'Any' },
            ...(therapists.data ?? []).map((t) => ({ value: String(t.id), label: t.name })),
          ]}
        />
      </Group>
      {!serviceId && <Text size="sm" c="dimmed">Choose a service to see free times.</Text>}
      {slots.isError && <Alert color="red">{errorMessage(slots.error)}</Alert>}
      {slots.isFetching && <Loader size="sm" aria-label="Finding free times" />}
      {slots.data?.length === 0 && <Text size="sm" c="dimmed">No free times on this date.</Text>}
      <Group gap="xs" mah={180} style={{ overflowY: 'auto' }}>
        {slots.data?.map((slot) => (
          <Button
            key={`${slot.therapistId}-${slot.startUtc}`}
            size="xs"
            variant={slot === chosen ? 'filled' : 'default'}
            aria-pressed={slot === chosen}
            onClick={() => onChange({ startUtc: slot.startUtc, therapistId: slot.therapistId, roomId: slot.roomIds[0] })}
          >
            {slot.startTime.slice(0, 5)} · {nameOf(therapists.data, slot.therapistId)}
          </Button>
        ))}
      </Group>
      {chosen && chosen.roomIds.length > 1 && (
        <NativeSelect
          label="Room"
          value={String(value.roomId)}
          onChange={(e) => onChange({ ...value, roomId: Number(e.currentTarget.value) })}
          data={chosen.roomIds.map((id) => ({ value: String(id), label: nameOf(rooms.data, id) }))}
        />
      )}
    </Stack>
  );
}
