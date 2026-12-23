import { Alert, Button, Group, Modal, Stack, Text, TextInput } from '@mantine/core';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { errorMessage } from '../api/client';

/** Adds an entry to a short list of names, such as categories. */
export function AddNamed({ label, existing, queryKey, create }) {
  const queryClient = useQueryClient();
  const [opened, setOpened] = useState(false);
  const [name, setName] = useState('');
  const mutation = useMutation({
    mutationFn: () => create(name.trim()),
    onSuccess: () => {
      setName('');
      queryClient.invalidateQueries({ queryKey });
    },
  });

  return (
    <>
      <Button variant="default" onClick={() => setOpened(true)}>
        {label}
      </Button>
      <Modal opened={opened} onClose={() => setOpened(false)} title={label}>
        <form
          onSubmit={(event) => {
            event.preventDefault();
            if (name.trim()) mutation.mutate();
          }}
        >
          <Stack>
            {mutation.isError && <Alert color="red">{errorMessage(mutation.error)}</Alert>}
            <Text size="sm" c="dimmed">
              {existing?.length ? existing.map((item) => item.name).join(', ') : 'None yet.'}
            </Text>
            <TextInput label="New name" maxLength={80} value={name} onChange={(e) => setName(e.currentTarget.value)} />
            <Group justify="flex-end">
              <Button type="submit" loading={mutation.isPending}>
                Add
              </Button>
            </Group>
          </Stack>
        </form>
      </Modal>
    </>
  );
}
