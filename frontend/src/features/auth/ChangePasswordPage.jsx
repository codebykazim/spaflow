import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, Paper, PasswordInput, Stack, Text, Title } from '@mantine/core';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { errorMessage } from '../../api/client';
import { changePassword } from './api';
import { useAuth } from './AuthContext';
import { passwordSchema } from './schema';

export function ChangePasswordPage() {
  const { user, signIn } = useAuth();
  const [result, setResult] = useState(null);
  const { register, handleSubmit, reset, formState } = useForm({
    resolver: zodResolver(passwordSchema),
    defaultValues: { currentPassword: '', newPassword: '', confirm: '' },
  });

  const submit = handleSubmit(async ({ currentPassword, newPassword }) => {
    setResult(null);
    try {
      await changePassword({ currentPassword, newPassword });
      // The change ends every session, so start a new one straight away.
      await signIn({ email: user.email, password: newPassword });
      reset();
      setResult({ color: 'teal', text: 'Your password has been changed.' });
    } catch (error) {
      setResult({ color: 'red', text: errorMessage(error) });
    }
  });

  const field = (name, label, autoComplete) => (
    <PasswordInput label={label} autoComplete={autoComplete} {...register(name)} error={formState.errors[name]?.message} />
  );

  return (
    <Paper withBorder p="xl" maw={420}>
      <form onSubmit={submit} noValidate>
        <Stack>
          <Title order={1} size="h3">
            Change password
          </Title>
          {user.mustChangePassword && <Text size="sm">Replace your temporary password to continue.</Text>}
          {result && <Alert color={result.color}>{result.text}</Alert>}
          {field('currentPassword', 'Current password', 'current-password')}
          {field('newPassword', 'New password', 'new-password')}
          {field('confirm', 'Repeat new password', 'new-password')}
          <Button type="submit" loading={formState.isSubmitting}>
            Save password
          </Button>
        </Stack>
      </form>
    </Paper>
  );
}
