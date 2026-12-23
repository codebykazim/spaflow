import { Alert, Badge, Button, Group, Modal, Pagination, Stack, Table, Text, TextInput, Title } from '@mantine/core';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { errorMessage } from '../../api/client';
import { ListState } from '../../components/ListState';
import { useListParams } from '../../hooks/useListParams';
import { useAuth } from '../auth/AuthContext';
import * as api from './api';
import { money, Receipt } from './Receipt';

const COLORS = { Pending: 'yellow', Paid: 'teal', Refunded: 'red', Cancelled: 'gray' };

export function SalesPage() {
  const isAdmin = useAuth().user.role === 'SpaAdmin';
  const queryClient = useQueryClient();
  const { page, search, setPage, setSearch } = useListParams();
  const [confirm, setConfirm] = useState(null);
  const list = useQuery({
    queryKey: ['sales', page, search],
    queryFn: () => api.listSales({ page, search: search || undefined }),
    placeholderData: keepPreviousData,
  });
  const receipt = useMutation({ mutationFn: api.getReceipt });
  const action = useMutation({
    mutationFn: ({ run, id }) => run(id),
    onSuccess: () => setConfirm(null),
    onSettled: () =>
      ['sales', 'appointments', 'dashboard'].forEach((key) => queryClient.invalidateQueries({ queryKey: [key] })),
  });
  const ask = (sale, label, run) => {
    action.reset();
    setConfirm({ sale, label, run });
  };

  return (
    <Stack>
      <Title order={1} size="h3">
        Sales
      </Title>
      <TextInput aria-label="Search sales" placeholder="Receipt or guest" value={search} onChange={(e) => setSearch(e.currentTarget.value)} maw={320} />
      {receipt.isError && <Alert color="red">{errorMessage(receipt.error)}</Alert>}
      <ListState query={list} empty="No sales yet.">
        <Table.ScrollContainer minWidth={640}>
          <Table bg="white" withTableBorder verticalSpacing="sm">
            <Table.Thead>
              <Table.Tr>
                {['Receipt', 'Date', 'Guest', 'Total', 'Status', ''].map((h) => (
                  <Table.Th key={h}>{h}</Table.Th>
                ))}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {list.data?.items.map((sale) => (
                <Table.Tr key={sale.id}>
                  <Table.Td>{sale.receiptNumber}</Table.Td>
                  <Table.Td>{sale.businessDate}</Table.Td>
                  <Table.Td>{sale.guestName ?? 'Walk-in'}</Table.Td>
                  <Table.Td>{money(sale.total)}</Table.Td>
                  <Table.Td>
                    <Badge color={COLORS[sale.status]}>{sale.status}</Badge>
                  </Table.Td>
                  <Table.Td>
                    <Group gap="xs" justify="flex-end" wrap="nowrap">
                      <Button size="xs" variant="default" onClick={() => receipt.mutate(sale.id)}>
                        Receipt
                      </Button>
                      {sale.status === 'Pending' && (
                        <Button size="xs" variant="light" color="red" onClick={() => ask(sale, 'Cancel sale', api.cancelSale)}>
                          Cancel
                        </Button>
                      )}
                      {isAdmin && sale.status === 'Paid' && (
                        <Button size="xs" variant="light" color="red" onClick={() => ask(sale, 'Refund sale', api.refundSale)}>
                          Refund
                        </Button>
                      )}
                    </Group>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
        {list.data && list.data.totalCount > list.data.pageSize && (
          <Pagination value={page} onChange={setPage} total={Math.ceil(list.data.totalCount / list.data.pageSize)} />
        )}
      </ListState>
      <Modal opened={!!confirm} onClose={() => setConfirm(null)} title={confirm?.label}>
        <Stack>
          {action.isError && <Alert color="red">{errorMessage(action.error)}</Alert>}
          <Text size="sm">
            {confirm?.sale.receiptNumber}, {confirm && money(confirm.sale.total)}. This cannot be undone.
          </Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setConfirm(null)}>
              Keep it
            </Button>
            <Button color="red" loading={action.isPending} onClick={() => action.mutate({ run: confirm.run, id: confirm.sale.id })}>
              {confirm?.label}
            </Button>
          </Group>
        </Stack>
      </Modal>
      <Receipt sale={receipt.data ?? null} onClose={() => receipt.reset()} />
    </Stack>
  );
}
