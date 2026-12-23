import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, Center, Paper, PasswordInput, Stack, TextInput, Title } from '@mantine/core';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Navigate } from 'react-router';
import { errorMessage } from '../../api/client';
import { homeFor } from '../../routes/roles';
import { useAuth } from './AuthContext';
import { loginSchema } from './schema';

export function LoginPage() {
  const { user, signIn } = useAuth();
  const [failure, setFailure] = useState(null);
  const { register, handleSubmit, formState } = useForm({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  });

  if (user) return <Navigate to={homeFor(user)} replace />;

  const submit = handleSubmit(async (values) => {
    setFailure(null);
    try {
      await signIn(values);
    } catch (error) {
      setFailure(errorMessage(error));
    }
  });

  return (
    <Center mih="100vh" bg="gray.0" p="md">
      <Paper withBorder p="xl" w={380}>
        <form onSubmit={submit} noValidate>
          <Stack>
            <Title order={1} size="h3">
              Sign in
            </Title>
            {failure && <Alert color="red">{failure}</Alert>}
            <TextInput label="Email" type="email" autoComplete="username" {...register('email')} error={formState.errors.email?.message} />
            <PasswordInput label="Password" autoComplete="current-password" {...register('password')} error={formState.errors.password?.message} />
            <Button type="submit" loading={formState.isSubmitting}>
              Sign in
            </Button>
          </Stack>
        </form>
      </Paper>
    </Center>
  );
}
