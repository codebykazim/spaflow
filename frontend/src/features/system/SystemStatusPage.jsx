import { Alert, Badge, Button, Group, Loader, Paper, Stack, Table, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { fetchHealth } from './api';

export function SystemStatusPage() {
  const { data, isPending, isError, refetch } = useQuery({
    queryKey: ['health'],
    queryFn: fetchHealth,
  });

  return (
    <Stack maw={640}>
      <Title order={1} size="h3">
        System status
      </Title>
      {isPending && <Loader aria-label="Checking system status" />}
      {isError && (
        <Alert color="red" title="The API could not be reached">
          <Group justify="space-between">
            Check that the backend is running.
            <Button variant="light" color="red" onClick={() => refetch()}>
              Try again
            </Button>
          </Group>
        </Alert>
      )}
      {data && !isError && (
        <Paper withBorder shadow="xs" p="md">
          <Table>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Dependency</Table.Th>
                <Table.Th>Status</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {data.checks.map((check) => (
                <Table.Tr key={check.name}>
                  <Table.Td>{check.name}</Table.Td>
                  <Table.Td>
                    <Badge color={check.status === 'Healthy' ? 'teal' : 'red'} variant="light">
                      {check.status}
                    </Badge>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Paper>
      )}
    </Stack>
  );
}
