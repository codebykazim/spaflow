import { Alert, Badge, Button, Group, Modal, Pagination, Stack, Table, Text, TextInput, Title } from '@mantine/core';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { errorMessage } from '../../api/client';
import { ListState } from '../../components/ListState';
import { TemporaryPassword } from '../../components/TemporaryPassword';
import { useListParams } from '../../hooks/useListParams';
import { ROLE_LABELS } from '../../routes/roles';
import { useAuth } from '../auth/AuthContext';
import { AddUserForm } from './AddUserForm';
import * as api from './api';

export function UsersPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const { page, search, setPage, setSearch } = useListParams();
  const [adding, setAdding] = useState(false);
  const [confirm, setConfirm] = useState(null);
  const [issued, setIssued] = useState(null);

  const users = useQuery({
    queryKey: ['users', page, search],
    queryFn: () => api.listUsers({ page, search: search || undefined }),
    placeholderData: keepPreviousData,
  });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['users'] });

  const create = useMutation({
    mutationFn: api.createUser,
    onSuccess: ({ user: added, temporaryPassword }) => {
      setAdding(false);
      setIssued({ email: added.email, password: temporaryPassword });
      refresh();
    },
  });
  const action = useMutation({
    mutationFn: ({ run }) => run(),
    onSuccess: () => {
      setConfirm(null);
      refresh();
    },
  });

  const ask = (title, message, label, run) => {
    action.reset();
    setConfirm({ title, message, label, run });
  };

  const toggle = (person) => {
    const next = !person.isActive;
    const label = next ? 'Activate' : 'Deactivate';
    const message = next ? `${person.email} will be able to sign in.` : `${person.email} will be signed out and blocked.`;
    ask(`${label} account`, message, label, () => api.setUserStatus(person.id, next));
  };

  const reset = (person) =>
    ask('Reset password', `${person.email} will be signed out and given a temporary password.`, 'Reset', async () => {
      const { password } = await api.resetPassword(person.id);
      setIssued({ email: person.email, password });
    });

  return (
    <Stack>
      <Group justify="space-between">
        <Title order={1} size="h3">
          Staff
        </Title>
        <Button
          onClick={() => {
            create.reset();
            setAdding(true);
          }}
        >
          Add person
        </Button>
      </Group>
      <TextInput
        aria-label="Search staff"
        placeholder="Search by name or email"
        value={search}
        onChange={(event) => setSearch(event.currentTarget.value)}
        maw={320}
      />

      <ListState query={users} empty="No one matches.">
        <Table.ScrollContainer minWidth={600}>
          <Table bg="white" withTableBorder verticalSpacing="sm">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Name</Table.Th>
                <Table.Th>Email</Table.Th>
                <Table.Th>Role</Table.Th>
                <Table.Th>Status</Table.Th>
                <Table.Th />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {users.data?.items.map((person) => (
                <Table.Tr key={person.id}>
                  <Table.Td>
                    {person.firstName} {person.lastName}
                  </Table.Td>
                  <Table.Td>{person.email}</Table.Td>
                  <Table.Td>{ROLE_LABELS[person.role]}</Table.Td>
                  <Table.Td>
                    <Badge color={person.isActive ? 'teal' : 'gray'}>{person.isActive ? 'Active' : 'Inactive'}</Badge>
                  </Table.Td>
                  <Table.Td>
                    {person.id !== user.id && (
                      <Group gap="xs" justify="flex-end" wrap="nowrap">
                        <Button size="xs" variant="default" onClick={() => reset(person)}>
                          Reset password
                        </Button>
                        <Button size="xs" variant="light" color={person.isActive ? 'red' : 'teal'} onClick={() => toggle(person)}>
                          {person.isActive ? 'Deactivate' : 'Activate'}
                        </Button>
                      </Group>
                    )}
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
        {users.data && users.data.totalCount > users.data.pageSize && (
          <Pagination value={page} onChange={setPage} total={Math.ceil(users.data.totalCount / users.data.pageSize)} />
        )}
      </ListState>

      <Modal opened={adding} onClose={() => setAdding(false)} title="Add person">
        <AddUserForm mutation={create} />
      </Modal>
      <Modal opened={!!confirm} onClose={() => setConfirm(null)} title={confirm?.title}>
        <Stack>
          {action.isError && <Alert color="red">{errorMessage(action.error)}</Alert>}
          <Text size="sm">{confirm?.message}</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirm(null)}>
              Cancel
            </Button>
            <Button loading={action.isPending} onClick={() => action.mutate(confirm)}>
              {confirm?.label}
            </Button>
          </Group>
        </Stack>
      </Modal>
      <TemporaryPassword account={issued} onClose={() => setIssued(null)} />
    </Stack>
  );
}
