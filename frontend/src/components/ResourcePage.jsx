import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert, Button, Checkbox, Group, Loader, Modal, NativeSelect, Pagination, Stack, Table, Text, TextInput, Textarea, Title,
} from '@mantine/core';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { errorMessage } from '../api/client';
import { useListParams } from '../hooks/useListParams';
import { ListState } from './ListState';

const blank = (fields) =>
  Object.fromEntries(fields.map((f) => [f.name, f.defaultValue ?? (f.type === 'checkbox' ? false : '')]));

// Inputs cannot show null, so absent values become empty strings.
const toForm = (fields, record) =>
  Object.fromEntries(fields.map((f) => [f.name, record[f.name] ?? (f.type === 'checkbox' ? false : '')]));

function ResourceForm({ fields, schema, initial, error, saving, onSubmit }) {
  const { register, handleSubmit, formState } = useForm({ resolver: zodResolver(schema), defaultValues: initial });

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate>
      <Stack>
        {error && <Alert color="red">{errorMessage(error)}</Alert>}
        {fields.map(({ name, label, type = 'text', options }) => {
          const props = { label, error: formState.errors[name]?.message, ...register(name) };
          if (type === 'checkbox') return <Checkbox key={name} {...props} />;
          if (type === 'textarea') return <Textarea key={name} {...props} autosize minRows={2} />;
          if (type === 'select') return <NativeSelect key={name} {...props} data={[{ value: '', label: 'Choose…' }, ...options]} />;
          return <TextInput key={name} {...props} type={type} />;
        })}
        <Button type="submit" loading={saving}>
          Save
        </Button>
      </Stack>
    </form>
  );
}

/** A searchable, paged list of one kind of item with create, edit and delete. */
export function ResourcePage({ title, singular, resource, api, columns, fields, schema, canEdit, rowActions, toolbar }) {
  const queryClient = useQueryClient();
  const { page, search, setPage, setSearch } = useListParams();
  // null when closed, {} for a new item, the loaded item when editing.
  const [editing, setEditing] = useState(null);
  const [deleting, setDeleting] = useState(null);

  const list = useQuery({
    queryKey: [resource, 'list', page, search],
    queryFn: () => api.list({ page, search: search || undefined }),
    placeholderData: keepPreviousData,
  });
  const done = () => {
    setEditing(null);
    setDeleting(null);
    queryClient.invalidateQueries({ queryKey: [resource] });
  };

  const open = useMutation({ mutationFn: (id) => api.get(id), onSuccess: setEditing });
  const save = useMutation({
    mutationFn: (values) => (editing.id ? api.update(editing.id, values) : api.create(values)),
    onSuccess: done,
  });
  const remove = useMutation({ mutationFn: (id) => api.remove(id), onSuccess: done });

  return (
    <Stack>
      <Group justify="space-between">
        <Title order={1} size="h3">
          {title}
        </Title>
        <Group>
          {toolbar}
          {canEdit && (
            <Button
              onClick={() => {
                save.reset();
                setEditing({});
              }}
            >
              Add {singular}
            </Button>
          )}
        </Group>
      </Group>
      <TextInput
        aria-label={`Search ${title.toLowerCase()}`}
        placeholder="Search"
        value={search}
        onChange={(event) => setSearch(event.currentTarget.value)}
        maw={320}
      />
      {open.isError && <Alert color="red">{errorMessage(open.error)}</Alert>}
      {open.isPending && <Loader size="sm" aria-label="Loading" />}

      <ListState query={list} empty="Nothing here yet.">
        <Table.ScrollContainer minWidth={600}>
          <Table bg="white" withTableBorder verticalSpacing="sm">
            <Table.Thead>
              <Table.Tr>
                {columns.map((column) => (
                  <Table.Th key={column.header}>{column.header}</Table.Th>
                ))}
                <Table.Th />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {list.data?.items.map((row) => (
                <Table.Tr key={row.id}>
                  {columns.map((column) => (
                    <Table.Td key={column.header}>{column.render(row)}</Table.Td>
                  ))}
                  <Table.Td>
                    <Group gap="xs" justify="flex-end" wrap="nowrap">
                      {rowActions?.(row)}
                      {canEdit && (
                        <>
                          <Button
                            size="xs"
                            variant="default"
                            onClick={() => {
                              save.reset();
                              open.mutate(row.id);
                            }}
                          >
                            Edit
                          </Button>
                          <Button
                            size="xs"
                            variant="light"
                            color="red"
                            onClick={() => {
                              remove.reset();
                              setDeleting(row);
                            }}
                          >
                            Delete
                          </Button>
                        </>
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

      <Modal opened={!!editing} onClose={() => setEditing(null)} title={editing?.id ? `Edit ${singular}` : `Add ${singular}`}>
        {editing && (
          <ResourceForm
            fields={fields}
            schema={schema}
            initial={editing.id ? toForm(fields, editing) : blank(fields)}
            error={save.error}
            saving={save.isPending}
            onSubmit={(values) => save.mutate(values)}
          />
        )}
      </Modal>
      <Modal opened={!!deleting} onClose={() => setDeleting(null)} title={`Delete ${singular}`}>
        <Stack>
          {remove.isError && <Alert color="red">{errorMessage(remove.error)}</Alert>}
          <Text size="sm">This removes the {singular} from all lists.</Text>
          <Group justify="flex-end">
            <Button variant="default" onClick={() => setDeleting(null)}>
              Cancel
            </Button>
            <Button color="red" loading={remove.isPending} onClick={() => remove.mutate(deleting.id)}>
              Delete
            </Button>
          </Group>
        </Stack>
      </Modal>
    </Stack>
  );
}
