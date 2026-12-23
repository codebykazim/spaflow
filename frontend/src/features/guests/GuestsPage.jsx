import { z } from 'zod';
import { resourceApi } from '../../api/resource';
import { ResourcePage } from '../../components/ResourcePage';
import { optional, optionalEmail, required } from '../../components/schemaFields';

const api = resourceApi('/api/guests');

const schema = z.object({
  firstName: required(80),
  lastName: required(80),
  phone: required(30),
  email: optionalEmail,
  dateOfBirth: z.string().transform((value) => value || null),
  gender: optional(30),
  address: optional(300),
  preferences: optional(1000),
  notes: optional(2000),
});

const columns = [
  { header: 'Name', render: (row) => `${row.firstName} ${row.lastName}` },
  { header: 'Phone', render: (row) => row.phone },
  { header: 'Email', render: (row) => row.email },
];

const fields = [
  { name: 'firstName', label: 'First name' },
  { name: 'lastName', label: 'Last name' },
  { name: 'phone', label: 'Phone', type: 'tel' },
  { name: 'email', label: 'Email', type: 'email' },
  { name: 'dateOfBirth', label: 'Date of birth', type: 'date' },
  { name: 'gender', label: 'Gender' },
  { name: 'address', label: 'Address' },
  { name: 'preferences', label: 'Preferences', type: 'textarea' },
  { name: 'notes', label: 'Notes', type: 'textarea' },
];

export function GuestsPage() {
  return (
    <ResourcePage title="Guests" singular="guest" resource="guests" api={api} schema={schema} columns={columns} fields={fields} canEdit />
  );
}
