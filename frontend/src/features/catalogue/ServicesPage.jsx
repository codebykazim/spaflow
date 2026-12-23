import { Badge } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { z } from 'zod';
import { AddNamed } from '../../components/AddNamed';
import { ResourcePage } from '../../components/ResourcePage';
import { chosen, required, wholeNumber } from '../../components/schemaFields';
import { useAuth } from '../auth/AuthContext';
import * as api from './api';

const schema = z.object({
  name: required(120),
  categoryId: chosen,
  requiredRoomTypeId: chosen,
  durationMinutes: wholeNumber(5, 480),
  price: z.coerce.number().min(0, 'At least 0').max(1_000_000).multipleOf(0.01, 'Two decimal places at most'),
  description: z.string().trim().max(1000),
  isActive: z.boolean(),
});

const toOptions = (items = []) => items.map((item) => ({ value: String(item.id), label: item.name }));
const nameOf = (items, id) => items?.find((item) => item.id === id)?.name;

export function ServicesPage() {
  const canEdit = useAuth().user.role === 'SpaAdmin';
  const categories = useQuery({ queryKey: ['categories'], queryFn: api.listCategories });
  const roomTypes = useQuery({ queryKey: ['roomTypes'], queryFn: api.listRoomTypes });

  return (
    <ResourcePage
      title="Services"
      singular="service"
      resource="services"
      api={api.services}
      schema={schema}
      canEdit={canEdit}
      toolbar={
        canEdit && (
          <>
            <AddNamed label="Categories" existing={categories.data} queryKey={['categories']} create={api.addCategory} />
            <AddNamed label="Room types" existing={roomTypes.data} queryKey={['roomTypes']} create={api.addRoomType} />
          </>
        )
      }
      columns={[
        { header: 'Name', render: (row) => row.name },
        { header: 'Category', render: (row) => nameOf(categories.data, row.categoryId) },
        { header: 'Minutes', render: (row) => row.durationMinutes },
        { header: 'Price', render: (row) => row.price.toFixed(2) },
        { header: 'Status', render: (row) => <Badge color={row.isActive ? 'teal' : 'gray'}>{row.isActive ? 'Active' : 'Inactive'}</Badge> },
      ]}
      fields={[
        { name: 'name', label: 'Name' },
        { name: 'categoryId', label: 'Category', type: 'select', options: toOptions(categories.data) },
        { name: 'requiredRoomTypeId', label: 'Room type needed', type: 'select', options: toOptions(roomTypes.data) },
        { name: 'durationMinutes', label: 'Duration (minutes)', type: 'number', defaultValue: 60 },
        { name: 'price', label: 'Price', type: 'number' },
        { name: 'description', label: 'Description', type: 'textarea' },
        { name: 'isActive', label: 'Active', type: 'checkbox', defaultValue: true },
      ]}
    />
  );
}
