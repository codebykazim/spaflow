import { Alert, Button, Group, NativeSelect, NumberInput, Paper, Stack, Text, TextInput, Title } from '@mantine/core';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { useSearchParams } from 'react-router';
import { errorMessage } from '../../api/client';
import * as api from './api';
import { money, Receipt, Totals } from './Receipt';

const TYPES = [
  { value: 'Service', label: 'Service' },
  { value: 'Package', label: 'Package' },
  { value: 'Membership', label: 'Membership' },
];

const asOptions = (items = [], blank = 'Choose…') => [
  { value: '', label: blank },
  ...items.map((item) => ({ value: String(item.id), label: item.name })),
];

export function CheckoutPage() {
  const [params, setParams] = useSearchParams();
  const appointmentId = Number(params.get('appointment')) || null;
  const appointment = useQuery({
    queryKey: ['appointments', 'one', appointmentId],
    queryFn: () => api.getAppointment(appointmentId),
    enabled: !!appointmentId,
  });

  if (appointmentId && appointment.isPending) return <Text>Loading…</Text>;
  if (appointment.isError) return <Alert color="red">{errorMessage(appointment.error)}</Alert>;
  // The key restarts the form when the appointment being billed changes.
  return <Till key={appointmentId ?? 'new'} appointment={appointment.data} onDone={() => setParams({})} />;
}

function Till({ appointment, onDone }) {
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [guestId, setGuestId] = useState(appointment?.guestId ?? null);
  const [items, setItems] = useState(() =>
    appointment
      ? [{ key: 0, type: 'Service', id: appointment.serviceId, quantity: 1, appointmentId: appointment.id, label: appointment.serviceName }]
      : [],
  );
  const [type, setType] = useState('Service');
  const [itemId, setItemId] = useState('');
  const [discount, setDiscount] = useState(0);
  const [method, setMethod] = useState('Cash');
  const [receipt, setReceipt] = useState(null);
  const nextKey = useRef(1);
  // The unpaid sale and its idempotency key, kept so that a retry repeats the same payment.
  const attempt = useRef(null);

  const guests = useQuery({ queryKey: ['guests', 'options', search], queryFn: () => api.findGuests(search) });
  const services = useQuery({ queryKey: ['options', 'services'], queryFn: api.listServices });
  const packages = useQuery({ queryKey: ['packages'], queryFn: api.listPackages });
  const plans = useQuery({ queryKey: ['plans'], queryFn: api.listPlans });
  const held = useQuery({ queryKey: ['guestPackages', guestId], queryFn: () => api.guestPackages(guestId), enabled: !!guestId });

  const catalogue = {
    Service: services.data,
    Package: packages.data?.filter((p) => p.isActive),
    Membership: plans.data?.filter((p) => p.isActive),
  }[type];

  const sale = {
    guestId,
    discount: Number(discount) || 0,
    items: items.map((i) => ({
      type: i.type,
      id: i.id,
      quantity: i.quantity,
      appointmentId: i.appointmentId ?? null,
      packagePurchaseId: i.packagePurchaseId ?? null,
    })),
  };
  const quote = useQuery({
    queryKey: ['quote', sale],
    queryFn: () => api.quoteSale(sale),
    enabled: items.length > 0,
    placeholderData: keepPreviousData,
    retry: false,
  });

  const pay = useMutation({
    mutationFn: async () => {
      const fingerprint = JSON.stringify([sale, method]);
      if (attempt.current?.fingerprint !== fingerprint) {
        const { id } = await api.createSale(sale);
        attempt.current = { fingerprint, id, total: quote.data.total, key: crypto.randomUUID() };
      }
      const { id, total, key } = attempt.current;
      return api.paySale(id, { method, amount: total }, key);
    },
    onSuccess: (paid) => {
      attempt.current = null;
      setItems([]);
      setDiscount(0);
      setReceipt(paid);
      queryClient.invalidateQueries({ queryKey: ['sales'] });
      queryClient.invalidateQueries({ queryKey: ['appointments'] });
      queryClient.invalidateQueries({ queryKey: ['dashboard'] });
      queryClient.invalidateQueries({ queryKey: ['guestPackages'] });
    },
  });

  const change = (key, patch) => setItems((all) => all.map((i) => (i.key === key ? { ...i, ...patch } : i)));
  const add = () => {
    const chosen = catalogue.find((c) => c.id === Number(itemId));
    setItems((all) => [...all, { key: nextKey.current++, type, id: chosen.id, quantity: 1, label: chosen.name }]);
    setItemId('');
  };

  return (
    <Stack maw={720}>
      <Title order={1} size="h3">
        Checkout
      </Title>

      <Paper withBorder p="md">
        <Stack>
          {appointment ? (
            <Text>
              {appointment.guestName} · {appointment.date} {appointment.startTime.slice(0, 5)}
            </Text>
          ) : (
            <Group grow>
              <TextInput label="Find guest" placeholder="Name or phone" value={search} onChange={(e) => setSearch(e.currentTarget.value)} />
              <NativeSelect
                label="Guest"
                value={guestId ?? ''}
                data={asOptions(guests.data, 'Walk-in')}
                onChange={(e) => setGuestId(Number(e.currentTarget.value) || null)}
              />
            </Group>
          )}
          <Group align="flex-end">
            <NativeSelect
              label="Type"
              data={TYPES}
              value={type}
              onChange={(e) => {
                setType(e.currentTarget.value);
                setItemId('');
              }}
            />
            <NativeSelect label="Item" data={asOptions(catalogue)} value={itemId} onChange={(e) => setItemId(e.currentTarget.value)} />
            <Button variant="default" disabled={!itemId} onClick={add}>
              Add to sale
            </Button>
          </Group>
        </Stack>
      </Paper>

      {items.length > 0 && (
        <Paper withBorder p="md">
          <Stack>
            {items.map((item) => {
              const usable = item.appointmentId
                ? (held.data ?? []).filter((p) => p.serviceId === item.id && p.sessionsLeft > 0)
                : [];
              return (
                <Group key={item.key} justify="space-between">
                  <Text>{item.label}</Text>
                  <Group gap="xs">
                    {usable.length > 0 && (
                      <NativeSelect
                        aria-label={`Package for ${item.label}`}
                        value={item.packagePurchaseId ?? ''}
                        data={[
                          { value: '', label: 'Pay normally' },
                          ...usable.map((p) => ({ value: String(p.id), label: `${p.packageName} (${p.sessionsLeft} left)` })),
                        ]}
                        onChange={(e) => change(item.key, { packagePurchaseId: Number(e.currentTarget.value) || null })}
                      />
                    )}
                    <Button size="xs" variant="subtle" color="red" onClick={() => setItems((all) => all.filter((i) => i.key !== item.key))}>
                      Remove
                    </Button>
                  </Group>
                </Group>
              );
            })}
            <NumberInput label="Discount" min={0} decimalScale={2} value={discount} onChange={setDiscount} maw={160} />
            {quote.isError && <Alert color="red">{errorMessage(quote.error)}</Alert>}
            {quote.data && !quote.isError && (
              <>
                <Totals sale={quote.data} />
                <Group align="flex-end">
                  <NativeSelect label="Payment method" data={['Cash', 'Card', 'Other']} value={method} onChange={(e) => setMethod(e.currentTarget.value)} />
                  <Button disabled={quote.isFetching} loading={pay.isPending} onClick={() => pay.mutate()}>
                    Take payment of {money(quote.data.total)}
                  </Button>
                </Group>
              </>
            )}
            {pay.isError && <Alert color="red">{errorMessage(pay.error)}</Alert>}
          </Stack>
        </Paper>
      )}

      <Receipt
        sale={receipt}
        onClose={() => {
          setReceipt(null);
          onDone();
        }}
      />
    </Stack>
  );
}
