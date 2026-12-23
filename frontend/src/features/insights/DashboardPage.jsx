import { Alert, Badge, Paper, SimpleGrid, Stack, Table, Text, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { errorMessage } from '../../api/client';
import { STATUS } from '../appointments/status';
import { money } from '../sales/Receipt';
import * as api from './api';
import { StatTile } from './StatTile';

export function DashboardPage() {
  const { data, error } = useQuery({ queryKey: ['dashboard'], queryFn: api.getDashboard, refetchInterval: 60_000 });

  if (error) return <Alert color="red">{errorMessage(error)}</Alert>;
  if (!data) return <Text>Loading…</Text>;

  // Figures the role may not see arrive as null and are left out.
  const tiles = [
    ['Appointments today', data.todayAppointments],
    ['Revenue today', data.todayRevenue === null ? null : money(data.todayRevenue)],
    ['Revenue this month', data.monthRevenue === null ? null : money(data.monthRevenue)],
    ['Guests', data.totalGuests],
    ['Rooms in use now', data.occupiedRooms === null ? null : `${data.occupiedRooms} of ${data.totalRooms}`],
  ].filter(([, value]) => value !== null);

  return (
    <Stack>
      <Title order={1} size="h3">
        Dashboard
      </Title>
      <SimpleGrid cols={{ base: 1, xs: 2, lg: 3 }}>
        {tiles.map(([label, value]) => (
          <StatTile key={label} label={label} value={value} />
        ))}
      </SimpleGrid>
      <Paper withBorder p="md">
        <Title order={2} size="h5" mb="sm">
          Coming up
        </Title>
        {data.upcoming.length === 0 ? (
          <Text c="dimmed">No upcoming appointments in the next week.</Text>
        ) : (
          <Table.ScrollContainer minWidth={520}>
            <Table>
              <Table.Tbody>
                {data.upcoming.map((a) => (
                  <Table.Tr key={a.id}>
                    <Table.Td>
                      {a.date} {a.startTime.slice(0, 5)}
                    </Table.Td>
                    <Table.Td>{a.guestName}</Table.Td>
                    <Table.Td>{a.serviceName}</Table.Td>
                    <Table.Td>{a.therapistName}</Table.Td>
                    <Table.Td>
                      <Badge color={STATUS[a.status].color}>{STATUS[a.status].label}</Badge>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </Paper>
    </Stack>
  );
}
