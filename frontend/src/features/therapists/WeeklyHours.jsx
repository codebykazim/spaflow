import { Button, Group, NativeSelect, Stack, Text, TextInput } from '@mantine/core';
import { useState } from 'react';

const DAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'].map((label, value) => ({
  label,
  value: String(value),
}));
const DEFAULTS = { shift: ['09:00:00', '17:00:00'], break: ['13:00:00', '14:00:00'] };

// The browser may give HH:mm or HH:mm:ss.
const withSeconds = (time) => (time.length === 5 ? `${time}:00` : time);

const toRows = ({ shifts, breaks }) =>
  [...shifts.map((p) => ({ ...p, kind: 'shift' })), ...breaks.map((p) => ({ ...p, kind: 'break' }))].map(
    (row, key) => ({ ...row, key }),
  );

export function WeeklyHours({ value, canEdit = false, saving, onSave }) {
  const [rows, setRows] = useState(() => toRows(value));

  const change = (key, patch) => setRows((all) => all.map((row) => (row.key === key ? { ...row, ...patch } : row)));
  const add = (kind) =>
    setRows((all) => {
      const [start, end] = DEFAULTS[kind];
      const dayOfWeek = all.at(-1)?.dayOfWeek ?? 1;
      return [...all, { key: Math.max(-1, ...all.map((r) => r.key)) + 1, kind, dayOfWeek, start, end }];
    });
  const pick = (kind) =>
    rows.filter((r) => r.kind === kind).map(({ dayOfWeek, start, end }) => ({ dayOfWeek, start, end }));

  return (
    <Stack gap="xs">
      {rows.length === 0 && <Text c="dimmed">No working hours set.</Text>}
      {rows.map((row) => {
        const name = row.kind === 'shift' ? 'Shift' : 'Break';
        return (
          <Group key={row.key} gap="xs">
            <Text size="sm" w={44}>
              {name}
            </Text>
            <NativeSelect
              aria-label={`${name} day`}
              data={DAYS}
              value={String(row.dayOfWeek)}
              disabled={!canEdit}
              onChange={(e) => change(row.key, { dayOfWeek: Number(e.currentTarget.value) })}
            />
            {['start', 'end'].map((field) => (
              <TextInput
                key={field}
                type="time"
                aria-label={`${name} ${field}`}
                value={row[field].slice(0, 5)}
                disabled={!canEdit}
                onChange={(e) => change(row.key, { [field]: withSeconds(e.currentTarget.value) })}
              />
            ))}
            {canEdit && (
              <Button size="xs" variant="subtle" color="red" onClick={() => setRows((all) => all.filter((r) => r.key !== row.key))}>
                Remove
              </Button>
            )}
          </Group>
        );
      })}
      {canEdit && (
        <Group mt="xs">
          <Button variant="default" size="xs" onClick={() => add('shift')}>
            Add shift
          </Button>
          <Button variant="default" size="xs" onClick={() => add('break')}>
            Add break
          </Button>
          <Button size="xs" loading={saving} onClick={() => onSave({ shifts: pick('shift'), breaks: pick('break') })}>
            Save hours
          </Button>
        </Group>
      )}
    </Stack>
  );
}
