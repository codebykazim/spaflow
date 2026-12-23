import { Alert, Anchor, Button, Group, Loader, Paper, Stack, Text, TextInput, Title } from '@mantine/core';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { errorMessage } from '../../api/client';
import { LinkPicker } from '../../components/LinkPicker';
import { useAuth } from '../auth/AuthContext';
import { services } from '../catalogue/api';
import * as api from './api';
import { WeeklyHours } from './WeeklyHours';

function TimeOffList({ items, canEdit, onAdd, onRemove, saving }) {
  const [form, setForm] = useState({ startDate: '', endDate: '', reason: '' });
  const input = (name, label, type) => (
    <TextInput
      type={type}
      label={label}
      value={form[name]}
      onChange={(e) => {
        const { value } = e.currentTarget;
        setForm((current) => ({ ...current, [name]: value }));
      }}
    />
  );

  return (
    <Stack gap="xs">
      {items.length === 0 && <Text c="dimmed">No time off recorded.</Text>}
      {items.map((item) => (
        <Group key={item.id}>
          <Text size="sm">
            {item.startDate} to {item.endDate}
            {item.reason ? ` · ${item.reason}` : ''}
          </Text>
          {canEdit && (
            <Button size="xs" variant="subtle" color="red" onClick={() => onRemove(item.id)}>
              Remove
            </Button>
          )}
        </Group>
      ))}
      {canEdit && (
        <Group align="flex-end">
          {input('startDate', 'First day', 'date')}
          {input('endDate', 'Last day', 'date')}
          {input('reason', 'Reason', 'text')}
          <Button
            variant="default"
            loading={saving}
            disabled={!form.startDate || !form.endDate}
            onClick={() => onAdd({ ...form, reason: form.reason || null })}
          >
            Add time off
          </Button>
        </Group>
      )}
    </Stack>
  );
}

export function TherapistPage() {
  const id = Number(useParams().id);
  const canEdit = useAuth().user.role === 'SpaAdmin';
  const queryClient = useQueryClient();
  const profile = useQuery({ queryKey: ['therapists', id], queryFn: () => api.therapists.get(id) });
  const schedule = useQuery({ queryKey: ['therapists', id, 'schedule'], queryFn: () => api.getSchedule(id) });

  const change = useMutation({
    mutationFn: (run) => run(),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['therapists', id, 'schedule'] }),
  });

  if (profile.isError || schedule.isError) return <Alert color="red">{errorMessage(profile.error ?? schedule.error)}</Alert>;
  if (profile.isPending || schedule.isPending) return <Loader aria-label="Loading" />;

  return (
    <Stack>
      <Anchor component={Link} to="/therapists" size="sm">
        Back to therapists
      </Anchor>
      <Group justify="space-between">
        <Title order={1} size="h3">
          {profile.data.firstName} {profile.data.lastName}
        </Title>
        {canEdit && (
          <LinkPicker
            label="Qualified services"
            queryKey={['therapists', id, 'services']}
            load={async () => (await api.therapists.get(id)).serviceIds}
            loadOptions={() => services.options()}
            save={(ids) => api.setServices(id, ids)}
          />
        )}
      </Group>
      {change.isError && <Alert color="red">{errorMessage(change.error)}</Alert>}
      {change.isSuccess && <Alert color="teal">Saved.</Alert>}

      <Paper withBorder p="md">
        <Title order={2} size="h5" mb="sm">
          Weekly hours
        </Title>
        <WeeklyHours
          value={schedule.data}
          canEdit={canEdit}
          saving={change.isPending}
          onSave={(week) => change.mutate(() => api.saveSchedule(id, week))}
        />
      </Paper>
      <Paper withBorder p="md">
        <Title order={2} size="h5" mb="sm">
          Time off
        </Title>
        <TimeOffList
          items={schedule.data.timeOff}
          canEdit={canEdit}
          saving={change.isPending}
          onAdd={(values) => change.mutate(() => api.addTimeOff(id, values))}
          onRemove={(timeOffId) => change.mutate(() => api.removeTimeOff(id, timeOffId))}
        />
      </Paper>
    </Stack>
  );
}
