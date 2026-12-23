import { Alert, Badge, Button, Group, Modal, Pagination, Stack, Table, Text, TextInput, Title } from '@mantine/core';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { errorMessage } from '../../api/client';
import { ListState } from '../../components/ListState';
import { TemporaryPassword } from '../../components/TemporaryPassword';
import { useListParams } from '../../hooks/useListParams';
import { AddTenantForm } from './AddTenantForm';
import * as api from './api';

export function TenantsPage() {
  const queryClient = useQueryClient();
  const { page, search, setPage, setSearch } = useListParams();
  const [adding, setAdding] = useState(false);
  const [confirm, setConfirm] = useState(null);
  const [issued, setIssued] = useState(null);

  const tenants = useQuery({
    queryKey: ['tenants', page, search],
    queryFn: () => api.listTenants({ page, search: search || undefined }),
    placeholderData: keepPreviousData,
  });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['tenants'] });

  const create = useMutation({
    mutationFn: api.createTenant,
    onSuccess: ({ adminEmail, temporaryPassword }) => {
      setAdding(false);
      setIssued({ email: adminEmail, password: temporaryPassword });
      refresh();
    },
  });
  const status = useMutation({
    mutationFn: ({ id, next }) => api.setTenantStatus(id, next),
    onSuccess: () => {
      setConfirm(null);
      refresh();
    },
  });

  return (
    <Stack>
      <Group justify="space-between">
        <Title order={1} size="h3">
          Spas
        </Title>
        <Button
          onClick={() => {
            create.reset();
            setAdding(true);
          }}
        >
          Add spa
        </Button>
      </Group>
      <TextInput
        aria-label="Search spas"
        placeholder="Search by name"
        value={search}
        onChange={(event) => setSearch(event.currentTarget.value)}
        maw={320}
      />

      <ListState query={tenants} empty="No spas match.">
        <Table.ScrollContainer minWidth={600}>
          <Table bg="white" withTableBorder verticalSpacing="sm">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Name</Table.Th>
                <Table.Th>Time zone</Table.Th>
                <Table.Th>Currency</Table.Th>
                <Table.Th>Status</Table.Th>
                <Table.Th />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {tenants.data?.items.map((tenant) => (
                <Table.Tr key={tenant.id}>
                  <Table.Td>{tenant.name}</Table.Td>
                  <Table.Td>{tenant.timeZoneId}</Table.Td>
                  <Table.Td>{tenant.currencyCode}</Table.Td>
                  <Table.Td>
                    <Badge color={tenant.status === 'Active' ? 'teal' : 'red'}>{tenant.status}</Badge>
                  </Table.Td>
                  <Table.Td ta="right">
                    <Button
                      size="xs"
                      variant="light"
                      color={tenant.status === 'Active' ? 'red' : 'teal'}
                      onClick={() => {
                        status.reset();
                        setConfirm(tenant);
                      }}
                    >
                      {tenant.status === 'Active' ? 'Suspend' : 'Reactivate'}
                    </Button>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
        {tenants.data && tenants.data.totalCount > tenants.data.pageSize && (
          <Pagination value={page} onChange={setPage} total={Math.ceil(tenants.data.totalCount / tenants.data.pageSize)} />
        )}
      </ListState>

      <Modal opened={adding} onClose={() => setAdding(false)} title="Add spa">
        <AddTenantForm mutation={create} />
      </Modal>
      <Modal opened={!!confirm} onClose={() => setConfirm(null)} title={confirm?.name}>
        <Stack>
          {status.isError && <Alert color="red">{errorMessage(status.error)}</Alert>}
          <Text size="sm">
            {confirm?.status === 'Active'
              ? 'Everyone at this spa will be signed out and blocked.'
              : 'Staff at this spa will be able to sign in again.'}
          </Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirm(null)}>
              Cancel
            </Button>
            <Button
              loading={status.isPending}
              onClick={() => status.mutate({ id: confirm.id, next: confirm.status === 'Active' ? 'Suspended' : 'Active' })}
            >
              Confirm
            </Button>
          </Group>
        </Stack>
      </Modal>
      <TemporaryPassword account={issued} onClose={() => setIssued(null)} />
    </Stack>
  );
}
