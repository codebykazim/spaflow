import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, NativeSelect, Stack, TextInput } from '@mantine/core';
import { useForm } from 'react-hook-form';
import { errorMessage } from '../../api/client';
import { ROLE_LABELS } from '../../routes/roles';
import { userSchema } from './schema';

const ROLES = ['SpaAdmin', 'Receptionist', 'Therapist'].map((value) => ({ value, label: ROLE_LABELS[value] }));

export function AddUserForm({ mutation }) {
  const { register, handleSubmit, formState } = useForm({
    resolver: zodResolver(userSchema),
    defaultValues: { firstName: '', lastName: '', email: '', role: 'Receptionist' },
  });
  const error = (name) => formState.errors[name]?.message;

  return (
    <form onSubmit={handleSubmit((values) => mutation.mutate(values))} noValidate>
      <Stack>
        {mutation.isError && <Alert color="red">{errorMessage(mutation.error)}</Alert>}
        <TextInput label="First name" {...register('firstName')} error={error('firstName')} />
        <TextInput label="Last name" {...register('lastName')} error={error('lastName')} />
        <TextInput label="Email" type="email" {...register('email')} error={error('email')} />
        <NativeSelect label="Role" data={ROLES} {...register('role')} />
        <Button type="submit" loading={mutation.isPending}>
          Add
        </Button>
      </Stack>
    </form>
  );
}
