import { Alert, Group, NativeSelect, Paper, SimpleGrid, Stack, Table, Text, TextInput, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { errorMessage } from '../../api/client';
import { money } from '../sales/Receipt';
import * as api from './api';
import { ChartCard } from './ChartCard';
import { StatTile } from './StatTile';

const isoDate = (date) =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;

export function ReportsPage() {
  const [from, setFrom] = useState(() => isoDate(new Date(new Date().getFullYear(), new Date().getMonth(), 1)));
  const [to, setTo] = useState(() => isoDate(new Date()));
  const [groupBy, setGroupBy] = useState('day');
  const range = { from, to };
  const ready = !!from && !!to;

  const report = (key, load, params = range) => ({
    queryKey: ['reports', key, params],
    queryFn: () => load(params),
    enabled: ready,
    retry: false,
  });
  const revenue = useQuery(report('revenue', api.getRevenue, { ...range, groupBy }));
  const methods = useQuery(report('methods', api.getByMethod));
  const appointments = useQuery(report('appointments', api.getAppointmentFigures));
  const services = useQuery(report('services', api.getPopularServices));
  const therapists = useQuery(report('therapists', api.getTherapistFigures));
  const failed = [revenue, methods, appointments, services, therapists].find((q) => q.isError);
  const figures = appointments.data;

  return (
    <Stack>
      <Title order={1} size="h3">
        Reports
      </Title>
      <Group>
        <TextInput type="date" label="From" value={from} onChange={(e) => setFrom(e.currentTarget.value)} />
        <TextInput type="date" label="To" value={to} onChange={(e) => setTo(e.currentTarget.value)} />
        <NativeSelect
          label="Group revenue by"
          value={groupBy}
          onChange={(e) => setGroupBy(e.currentTarget.value)}
          data={[
            { value: 'day', label: 'Day' },
            { value: 'month', label: 'Month' },
          ]}
        />
      </Group>
      {failed && <Alert color="red">{errorMessage(failed.error)}</Alert>}

      {figures && (
        <SimpleGrid cols={{ base: 2, md: 4 }}>
          <StatTile label="Appointments" value={figures.total} />
          <StatTile label="Completed" value={figures.completed} />
          <StatTile label="Cancellation rate" value={`${Math.round(figures.cancellationRate * 1000) / 10}%`} />
          <StatTile label="No-shows" value={figures.noShow} />
        </SimpleGrid>
      )}

      {revenue.data && (
        <ChartCard
          title="Revenue"
          over
          format={money}
          columns={['Period', 'Amount']}
          rows={revenue.data.map((r) => ({ label: r.period, value: r.amount }))}
        />
      )}
      <SimpleGrid cols={{ base: 1, md: 2 }}>
        {methods.data && (
          <ChartCard
            title="Revenue by payment method"
            format={money}
            columns={['Method', 'Amount']}
            rows={methods.data.map((m) => ({ label: m.method, value: m.amount }))}
          />
        )}
        {services.data && (
          <ChartCard
            title="Popular services"
            columns={['Service', 'Bookings']}
            rows={services.data.map((s) => ({ label: s.name, value: s.bookings }))}
          />
        )}
      </SimpleGrid>

      {therapists.data && (
        <Paper withBorder p="md">
          <Title order={2} size="h5" mb="sm">
            Therapist performance
          </Title>
          {therapists.data.length === 0 ? (
            <Text c="dimmed">Nothing in this period.</Text>
          ) : (
            <Table.ScrollContainer minWidth={520}>
              <Table>
                <Table.Thead>
                  <Table.Tr>
                    {['Therapist', 'Completed', 'Hours', 'Treatment value', 'Cancelled', 'No-show'].map((h) => (
                      <Table.Th key={h}>{h}</Table.Th>
                    ))}
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {therapists.data.map((t) => (
                    <Table.Tr key={t.name}>
                      <Table.Td>{t.name}</Table.Td>
                      <Table.Td>{t.completed}</Table.Td>
                      <Table.Td>{(t.minutes / 60).toFixed(1)}</Table.Td>
                      <Table.Td>{money(t.value)}</Table.Td>
                      <Table.Td>{t.cancelled}</Table.Td>
                      <Table.Td>{t.noShow}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Table.ScrollContainer>
          )}
        </Paper>
      )}
    </Stack>
  );
}
