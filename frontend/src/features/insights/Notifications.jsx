import { ActionIcon, Indicator, Menu, Text } from '@mantine/core';
import { IconBell } from '@tabler/icons-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import * as api from './api';

export function Notifications() {
  const queryClient = useQueryClient();
  const { data } = useQuery({ queryKey: ['notifications'], queryFn: api.getNotifications, refetchInterval: 30_000 });
  const seen = useMutation({
    mutationFn: api.markRead,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['notifications'] }),
  });
  const unread = data?.unread ?? 0;

  return (
    <Menu
      width={320}
      position="bottom-end"
      onOpen={() => {
        if (unread > 0) seen.mutate(data.items[0].id);
      }}
    >
      <Indicator disabled={unread === 0} label={unread > 99 ? '99+' : unread} size={16}>
        <Menu.Target>
          <ActionIcon variant="default" aria-label={`Notifications, ${unread > 99 ? 'more than 99' : unread} unread`}>
            <IconBell size={18} />
          </ActionIcon>
        </Menu.Target>
      </Indicator>
      <Menu.Dropdown>
        {!data?.items.length && <Menu.Label>No notifications yet.</Menu.Label>}
        {data?.items.map((n) => (
          <Menu.Item key={n.id}>
            <Text size="sm">
              {n.guestName}: appointment {n.kind}
            </Text>
            <Text size="xs" c="dimmed">
              {n.date}
            </Text>
          </Menu.Item>
        ))}
      </Menu.Dropdown>
    </Menu>
  );
}
