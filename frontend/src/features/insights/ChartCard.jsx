import { Box, Button, Group, Paper, Stack, Table, Text, Title, Tooltip } from '@mantine/core';
import { useId, useState } from 'react';

// One series, so one hue and no legend. Slot 1 of the validated reference palette.
const HUE = '#2a78d6';

/** Columns over time. Refunds can make a period negative, so the zero line floats. */
function Columns({ rows, format }) {
  const high = Math.max(0, ...rows.map((r) => r.value));
  const low = Math.min(0, ...rows.map((r) => r.value));
  const span = high - low || 1;
  const zero = (high / span) * 100;

  return (
    <Box>
      <Text size="xs" c="dimmed">
        {format(high)}
      </Text>
      <Box pos="relative" h={180} style={{ display: 'flex', gap: 2 }}>
        <Box pos="absolute" left={0} right={0} top={`${zero}%`} style={{ borderTop: '1px solid var(--mantine-color-gray-4)' }} />
        {rows.map(({ label, value }) => (
          <Tooltip key={label} label={`${label}: ${format(value)}`}>
            <Box pos="relative" h="100%" style={{ flex: 1, minWidth: 0 }} role="img" tabIndex={0} aria-label={`${label}: ${format(value)}`}>
              <Box
                pos="absolute"
                left={0}
                right={0}
                mx="auto"
                maw={32}
                top={`${value >= 0 ? zero - (value / span) * 100 : zero}%`}
                h={`${(Math.abs(value) / span) * 100}%`}
                bg={HUE}
                style={{ borderRadius: value >= 0 ? '4px 4px 0 0' : '0 0 4px 4px' }}
              />
            </Box>
          </Tooltip>
        ))}
      </Box>
      {low < 0 && (
        <Text size="xs" c="dimmed">
          {format(low)}
        </Text>
      )}
      <Group justify="space-between">
        <Text size="xs" c="dimmed">
          {rows[0].label}
        </Text>
        <Text size="xs" c="dimmed">
          {rows.at(-1).label}
        </Text>
      </Group>
    </Box>
  );
}

/** Named categories, each with its value written beside the bar. */
function Bars({ rows, format }) {
  const top = Math.max(1, ...rows.map((r) => Math.abs(r.value)));

  return (
    <Stack gap="xs">
      {rows.map(({ label, value }) => (
        <Tooltip key={label} label={`${label}: ${format(value)}`}>
          <Box>
            <Group justify="space-between" wrap="nowrap">
              <Text size="sm">{label}</Text>
              <Text size="sm">{format(value)}</Text>
            </Group>
            <Box h={8} w={`${(Math.max(value, 0) / top) * 100}%`} bg={HUE} style={{ borderRadius: '0 4px 4px 0' }} />
          </Box>
        </Tooltip>
      ))}
    </Stack>
  );
}

export function ChartCard({ title, columns, rows, format = String, over = false }) {
  const [asTable, setAsTable] = useState(false);
  const id = useId();
  const Chart = over ? Columns : Bars;

  return (
    <Paper withBorder p="md" component="section" aria-labelledby={id}>
      <Group justify="space-between" mb="sm">
        <Title order={2} size="h5" id={id}>
          {title}
        </Title>
        {rows.length > 0 && (
          <Button size="xs" variant="subtle" onClick={() => setAsTable((v) => !v)}>
            {asTable ? 'Show chart' : 'Show table'}
          </Button>
        )}
      </Group>
      {rows.length === 0 && <Text c="dimmed">Nothing in this period.</Text>}
      {rows.length > 0 && !asTable && <Chart rows={rows} format={format} />}
      {rows.length > 0 && asTable && (
        <Table>
          <Table.Thead>
            <Table.Tr>
              {columns.map((c) => (
                <Table.Th key={c}>{c}</Table.Th>
              ))}
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {rows.map(({ label, value }) => (
              <Table.Tr key={label}>
                <Table.Td>{label}</Table.Td>
                <Table.Td>{format(value)}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      )}
    </Paper>
  );
}
