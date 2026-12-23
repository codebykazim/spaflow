import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, Stack, TextInput } from '@mantine/core';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { errorMessage } from '../../api/client';

const required = z.string().trim().min(1, 'Required');
const schema = z.object({
  name: required.max(150),
  slug: required.regex(/^[a-z0-9]+(-[a-z0-9]+)*$/, 'Use lowercase letters, numbers and hyphens'),
  timeZoneId: required,
  currencyCode: z.string().regex(/^[A-Z]{3}$/, 'Three capital letters, such as PKR'),
  adminFirstName: required.max(80),
  adminLastName: required.max(80),
  adminEmail: z.email('Enter a valid email address'),
});

const FIELDS = [
  ['name', 'Spa name'],
  ['slug', 'Short identifier'],
  ['timeZoneId', 'Time zone'],
  ['currencyCode', 'Currency'],
  ['adminFirstName', 'Admin first name'],
  ['adminLastName', 'Admin last name'],
  ['adminEmail', 'Admin email'],
];

export function AddTenantForm({ mutation }) {
  const { register, handleSubmit, formState } = useForm({
    resolver: zodResolver(schema),
    defaultValues: {
      name: '',
      slug: '',
      timeZoneId: Intl.DateTimeFormat().resolvedOptions().timeZone,
      currencyCode: '',
      adminFirstName: '',
      adminLastName: '',
      adminEmail: '',
    },
  });

  return (
    <form onSubmit={handleSubmit((values) => mutation.mutate(values))} noValidate>
      <Stack>
        {mutation.isError && <Alert color="red">{errorMessage(mutation.error)}</Alert>}
        {FIELDS.map(([name, label]) => (
          <TextInput key={name} label={label} {...register(name)} error={formState.errors[name]?.message} />
        ))}
        <Button type="submit" loading={mutation.isPending}>
          Create spa
        </Button>
      </Stack>
    </form>
  );
}
