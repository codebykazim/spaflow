import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Badge, Button, Checkbox, Group, Modal, NativeSelect, Stack, Table, TextInput, Title } from '@mantine/core';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { errorMessage } from '../../api/client';
import { required, wholeNumber } from '../../components/schemaFields';
import { useAuth } from '../auth/AuthContext';
import * as api from './api';
import { money } from './Receipt';

const price = z.coerce.number().min(0, 'At least 0').max(1_000_000).multipleOf(0.01, 'Two decimal places at most');

const planSchema = z.object({
  name: required(120),
  price,
  durationDays: wholeNumber(1, 3660),
  // Entered as a percentage, sent as a fraction.
  serviceDiscountRate: z.coerce.number().min(0).max(100).transform((v) => Math.round(v * 100) / 10000),
  benefitsText: z.string().trim().max(1000),
  isActive: z.boolean(),
});
const packageSchema = z.object({
  name: required(120),
  serviceId: z.coerce.number().int().positive('Choose one'),
  sessionCount: wholeNumber(1, 200),
  price,
  validityDays: wholeNumber(1, 3660),
  isActive: z.boolean(),
});

function EditForm({ fields, schema, initial, save, onDone }) {
  const { register, handleSubmit, formState } = useForm({ resolver: zodResolver(schema), defaultValues: initial });
  const mutation = useMutation({ mutationFn: save, onSuccess: onDone });

  return (
    <form onSubmit={handleSubmit((values) => mutation.mutate(values))} noValidate>
      <Stack>
        {mutation.isError && <Alert color="red">{errorMessage(mutation.error)}</Alert>}
        {fields.map(([name, label, type = 'text', options]) => {
          const props = { label, error: formState.errors[name]?.message, ...register(name) };
          if (type === 'select') return <NativeSelect key={name} {...props} data={options} />;
          return <TextInput key={name} {...props} type={type} />;
        })}
        <Checkbox label="On sale" {...register('isActive')} />
        <Button type="submit" loading={mutation.isPending}>
          Save
        </Button>
      </Stack>
    </form>
  );
}

function Section({ title, addLabel, queryKey, load, columns, canEdit, fields, schema, blank, toForm, save }) {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState(null);
  const list = useQuery({ queryKey: [queryKey], queryFn: load });
  const done = () => {
    setEditing(null);
    queryClient.invalidateQueries({ queryKey: [queryKey] });
  };

  return (
    <Stack>
      <Group justify="space-between">
        <Title order={2} size="h4">
          {title}
        </Title>
        {canEdit && <Button onClick={() => setEditing({})}>{addLabel}</Button>}
      </Group>
      {list.isError && <Alert color="red">{errorMessage(list.error)}</Alert>}
      <Table bg="white" withTableBorder verticalSpacing="sm">
        <Table.Thead>
          <Table.Tr>
            {columns.map(([header]) => (
              <Table.Th key={header}>{header}</Table.Th>
            ))}
            <Table.Th />
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {list.data?.map((row) => (
            <Table.Tr key={row.id}>
              {columns.map(([header, render]) => (
                <Table.Td key={header}>{render(row)}</Table.Td>
              ))}
              <Table.Td ta="right">
                {!row.isActive && <Badge color="gray">Not on sale</Badge>}{' '}
                {canEdit && (
                  <Button size="xs" variant="default" onClick={() => setEditing(row)}>
                    Edit
                  </Button>
                )}
              </Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
      <Modal opened={!!editing} onClose={() => setEditing(null)} title={editing?.id ? `Edit ${editing.name}` : addLabel}>
        {editing && (
          <EditForm
            fields={fields}
            schema={schema}
            initial={editing.id ? toForm(editing) : blank}
            save={(values) => save(editing.id, values)}
            onDone={done}
          />
        )}
      </Modal>
    </Stack>
  );
}

export function PlansPage() {
  const canEdit = useAuth().user.role === 'SpaAdmin';
  const services = useQuery({ queryKey: ['options', 'services'], queryFn: api.listServices });
  const serviceOptions = [
    { value: '', label: 'Choose…' },
    ...(services.data ?? []).map((s) => ({ value: String(s.id), label: s.name })),
  ];

  return (
    <Stack gap="xl">
      <Title order={1} size="h3">
        Memberships and packages
      </Title>
      <Section
        title="Membership plans"
        addLabel="Add plan"
        queryKey="plans"
        load={api.listPlans}
        canEdit={canEdit}
        schema={planSchema}
        save={api.savePlan}
        columns={[
          ['Name', (p) => p.name],
          ['Price', (p) => money(p.price)],
          ['Days', (p) => p.durationDays],
          ['Service discount', (p) => `${Math.round(p.serviceDiscountRate * 10000) / 100}%`],
        ]}
        blank={{ name: '', price: '', durationDays: 30, serviceDiscountRate: 0, benefitsText: '', isActive: true }}
        toForm={({ id, serviceDiscountRate, ...plan }) => ({ ...plan, serviceDiscountRate: serviceDiscountRate * 100 })}
        fields={[
          ['name', 'Name'],
          ['price', 'Price', 'number'],
          ['durationDays', 'Length (days)', 'number'],
          ['serviceDiscountRate', 'Service discount (%)', 'number'],
          ['benefitsText', 'Benefits'],
        ]}
      />
      <Section
        title="Packages"
        addLabel="Add package"
        queryKey="packages"
        load={api.listPackages}
        canEdit={canEdit}
        schema={packageSchema}
        save={api.savePackage}
        columns={[
          ['Name', (p) => p.name],
          ['Service', (p) => services.data?.find((s) => s.id === p.serviceId)?.name],
          ['Sessions', (p) => p.sessionCount],
          ['Price', (p) => money(p.price)],
          ['Valid days', (p) => p.validityDays],
        ]}
        blank={{ name: '', serviceId: '', sessionCount: 5, price: '', validityDays: 180, isActive: true }}
        toForm={({ id, ...pack }) => pack}
        fields={[
          ['name', 'Name'],
          ['serviceId', 'Service', 'select', serviceOptions],
          ['sessionCount', 'Sessions', 'number'],
          ['price', 'Price', 'number'],
          ['validityDays', 'Valid for (days)', 'number'],
        ]}
      />
    </Stack>
  );
}
