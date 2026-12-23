import { Alert, Button, Group, Modal, MultiSelect, Stack } from '@mantine/core';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { errorMessage } from '../api/client';

/** A button that edits which other items are linked to one item. */
export function LinkPicker({ label, queryKey, load, loadOptions, save }) {
  const queryClient = useQueryClient();
  const [opened, setOpened] = useState(false);
  const [selected, setSelected] = useState(null);

  const current = useQuery({ queryKey, queryFn: load, enabled: opened });
  const options = useQuery({ queryKey: ['options', label], queryFn: loadOptions, enabled: opened });
  const close = () => {
    setOpened(false);
    setSelected(null);
  };
  const mutation = useMutation({
    mutationFn: save,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey });
      close();
    },
  });
  const value = selected ?? current.data?.map(String) ?? [];
  const failure = current.error ?? options.error ?? mutation.error;

  return (
    <>
      <Button size="xs" variant="default" onClick={() => setOpened(true)}>
        {label}
      </Button>
      <Modal opened={opened} onClose={close} title={label}>
        <Stack>
          {failure && <Alert color="red">{errorMessage(failure)}</Alert>}
          <MultiSelect
            aria-label={label}
            data={options.data?.map((item) => ({ value: String(item.id), label: item.name })) ?? []}
            value={value}
            onChange={setSelected}
            searchable
            comboboxProps={{ withinPortal: false }}
          />
          <Group justify="flex-end">
            <Button
              disabled={!current.data || !options.data}
              loading={mutation.isPending}
              onClick={() => mutation.mutate(value.map(Number))}
            >
              Save
            </Button>
          </Group>
        </Stack>
      </Modal>
    </>
  );
}
