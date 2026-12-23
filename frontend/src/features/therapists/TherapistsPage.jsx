import { Badge, Button } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router';
import { z } from 'zod';
import { ResourcePage } from '../../components/ResourcePage';
import { optional, optionalEmail, required } from '../../components/schemaFields';
import { useAuth } from '../auth/AuthContext';
import { listUsers } from '../users/api';
import { therapists } from './api';

const schema = z.object({
  firstName: required(80),
  lastName: required(80),
  phone: required(30),
  email: optionalEmail,
  bio: optional(1000),
  userId: z.coerce.number().transform((value) => value || null),
  isActive: z.boolean(),
});

export function TherapistsPage() {
  const canEdit = useAuth().user.role === 'SpaAdmin';
  // Only admins can list accounts, and only they can link one.
  const accounts = useQuery({
    queryKey: ['users', 'therapistAccounts'],
    queryFn: async () => (await listUsers({ pageSize: 100 })).items.filter((u) => u.role === 'Therapist'),
    enabled: canEdit,
  });

  return (
    <ResourcePage
      title="Therapists"
      singular="therapist"
      resource="therapists"
      api={therapists}
      schema={schema}
      canEdit={canEdit}
      columns={[
        { header: 'Name', render: (row) => `${row.firstName} ${row.lastName}` },
        { header: 'Phone', render: (row) => row.phone },
        { header: 'Status', render: (row) => <Badge color={row.isActive ? 'teal' : 'gray'}>{row.isActive ? 'Active' : 'Inactive'}</Badge> },
      ]}
      rowActions={(row) => (
        <Button size="xs" variant="default" component={Link} to={`/therapists/${row.id}`}>
          Schedule
        </Button>
      )}
      fields={[
        { name: 'firstName', label: 'First name' },
        { name: 'lastName', label: 'Last name' },
        { name: 'phone', label: 'Phone', type: 'tel' },
        { name: 'email', label: 'Email', type: 'email' },
        {
          name: 'userId',
          label: 'Sign-in account',
          type: 'select',
          options: (accounts.data ?? []).map((u) => ({ value: String(u.id), label: u.email })),
        },
        { name: 'bio', label: 'Bio', type: 'textarea' },
        { name: 'isActive', label: 'Active', type: 'checkbox', defaultValue: true },
      ]}
    />
  );
}
