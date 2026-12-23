import { Alert, Button, NativeSelect, Stack, TextInput, Textarea } from '@mantine/core';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { errorMessage } from '../../api/client';
import * as api from './api';
import { SlotPicker } from './SlotPicker';

const options = (items = []) => [
  { value: '', label: 'Choose…' },
  ...items.map((item) => ({ value: String(item.id), label: item.name })),
];

export function BookingForm({ date, onBooked }) {
  const [search, setSearch] = useState('');
  const [guestId, setGuestId] = useState('');
  const [serviceId, setServiceId] = useState('');
  const [slot, setSlot] = useState(null);
  const [notes, setNotes] = useState('');
  const guests = useQuery({ queryKey: ['guests', 'options', search], queryFn: () => api.findGuests(search) });
  const services = useQuery({ queryKey: ['options', 'services'], queryFn: api.listServices });
  const booking = useMutation({
    mutationFn: () =>
      api.book({ guestId: Number(guestId), serviceId: Number(serviceId), ...slot, notes: notes.trim() || null }),
    onSuccess: onBooked,
  });

  return (
    <Stack>
      {booking.isError && <Alert color="red">{errorMessage(booking.error)}</Alert>}
      <TextInput label="Find guest" placeholder="Name or phone" value={search} onChange={(e) => setSearch(e.currentTarget.value)} />
      <NativeSelect label="Guest" value={guestId} data={options(guests.data)} onChange={(e) => setGuestId(e.currentTarget.value)} />
      <NativeSelect
        label="Service"
        value={serviceId}
        data={options(services.data)}
        onChange={(e) => {
          setServiceId(e.currentTarget.value);
          setSlot(null);
        }}
      />
      <SlotPicker serviceId={Number(serviceId) || null} initialDate={date} value={slot} onChange={setSlot} />
      <Textarea label="Notes" maxLength={1000} value={notes} onChange={(e) => setNotes(e.currentTarget.value)} />
      <Button disabled={!guestId || !serviceId || !slot} loading={booking.isPending} onClick={() => booking.mutate()}>
        Confirm booking
      </Button>
    </Stack>
  );
}
