import { NativeSelect } from '@mantine/core';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { z } from 'zod';
import { AddNamed } from '../../components/AddNamed';
import { LinkPicker } from '../../components/LinkPicker';
import { ResourcePage } from '../../components/ResourcePage';
import { chosen, required, wholeNumber } from '../../components/schemaFields';
import { useAuth } from '../auth/AuthContext';
import * as api from './api';

const schema = z.object({ name: required(80), roomTypeId: chosen, capacity: wholeNumber(1, 100) });
const STATUSES = ['Active', 'Maintenance', 'Inactive'];

export function RoomsPage() {
  const canEdit = useAuth().user.role === 'SpaAdmin';
  const queryClient = useQueryClient();
  const roomTypes = useQuery({ queryKey: ['roomTypes'], queryFn: api.listRoomTypes });
  const status = useMutation({
    mutationFn: ({ id, value }) => api.setRoomStatus(id, value),
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['rooms'] }),
  });

  return (
    <ResourcePage
      title="Rooms"
      singular="room"
      resource="rooms"
      api={api.rooms}
      schema={schema}
      canEdit={canEdit}
      toolbar={
        canEdit && <AddNamed label="Room types" existing={roomTypes.data} queryKey={['roomTypes']} create={api.addRoomType} />
      }
      columns={[
        { header: 'Name', render: (row) => row.name },
        { header: 'Type', render: (row) => roomTypes.data?.find((type) => type.id === row.roomTypeId)?.name },
        { header: 'Capacity', render: (row) => row.capacity },
        {
          header: 'Status',
          render: (row) =>
            canEdit ? (
              <NativeSelect
                aria-label={`Status of ${row.name}`}
                size="xs"
                data={STATUSES}
                value={row.status}
                onChange={(event) => status.mutate({ id: row.id, value: event.currentTarget.value })}
              />
            ) : (
              row.status
            ),
        },
      ]}
      rowActions={
        canEdit
          ? (row) => (
              <LinkPicker
                label="Services"
                queryKey={['rooms', row.id, 'services']}
                load={async () => (await api.rooms.get(row.id)).serviceIds}
                loadOptions={() => api.services.options()}
                save={(ids) => api.setRoomServices(row.id, ids)}
              />
            )
          : undefined
      }
      fields={[
        { name: 'name', label: 'Name' },
        {
          name: 'roomTypeId',
          label: 'Room type',
          type: 'select',
          options: (roomTypes.data ?? []).map((type) => ({ value: String(type.id), label: type.name })),
        },
        { name: 'capacity', label: 'Capacity', type: 'number', defaultValue: 1 },
      ]}
    />
  );
}
