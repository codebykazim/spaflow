import { Button, Divider, Group, Modal, Stack, Table, Text } from '@mantine/core';

export const money = (amount) => amount.toFixed(2);

export function Totals({ sale }) {
  return (
    <Stack gap={4}>
      {[
        ['Subtotal', sale.subtotal],
        ['Discount', -sale.discountTotal],
        ['Tax', sale.taxTotal],
        ['Total', sale.total],
      ].map(([label, amount]) => (
        <Group key={label} justify="space-between">
          <Text fw={label === 'Total' ? 700 : 400}>{label}</Text>
          <Text fw={label === 'Total' ? 700 : 400}>{money(amount)}</Text>
        </Group>
      ))}
    </Stack>
  );
}

export function Receipt({ sale, onClose }) {
  return (
    <Modal opened={!!sale} onClose={onClose} title="Receipt" size="lg">
      {sale && (
        <Stack id="receipt">
          <Text>
            {sale.receiptNumber} · {sale.businessDate} · {sale.status}
            {sale.method ? ` · ${sale.method}` : ''}
          </Text>
          {sale.guestName && <Text size="sm">{sale.guestName}</Text>}
          <Table>
            <Table.Tbody>
              {sale.items.map((line, index) => (
                <Table.Tr key={index}>
                  <Table.Td>{line.description}</Table.Td>
                  <Table.Td>× {line.quantity}</Table.Td>
                  <Table.Td ta="right">{money(line.lineTotal)}</Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
          <Divider />
          <Totals sale={sale} />
          <Button variant="default" className="no-print" onClick={() => window.print()}>
            Print
          </Button>
        </Stack>
      )}
    </Modal>
  );
}
