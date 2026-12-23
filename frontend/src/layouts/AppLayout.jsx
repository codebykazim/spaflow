import { AppShell, Burger, Button, Group, NavLink, Text } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import {
  IconActivity, IconAddressBook, IconChartBar, IconLayoutDashboard, IconBuildingStore, IconCalendar, IconCash, IconDoor, IconKey, IconMassage, IconReceipt, IconTicket, IconUserHeart, IconUsers,
} from '@tabler/icons-react';
import { Link, Outlet, useLocation } from 'react-router';
import { useAuth } from '../features/auth/AuthContext';
import { GlobalSearch } from '../features/insights/GlobalSearch';
import { Notifications } from '../features/insights/Notifications';
import { ROLE_LABELS } from '../routes/roles';

// A section is added here only once it works. Items without roles are for everyone.
const NAV_ITEMS = [
  { to: '/tenants', label: 'Spas', icon: IconBuildingStore, roles: ['SuperAdmin'] },
  { to: '/dashboard', label: 'Dashboard', icon: IconLayoutDashboard, roles: ['SpaAdmin', 'Receptionist', 'Therapist'] },
  { to: '/users', label: 'Staff', icon: IconUsers, roles: ['SpaAdmin'] },
  { to: '/reports', label: 'Reports', icon: IconChartBar, roles: ['SpaAdmin'] },
  { to: '/schedule', label: 'Schedule', icon: IconCalendar, roles: ['SpaAdmin', 'Receptionist', 'Therapist'] },
  { to: '/guests', label: 'Guests', icon: IconAddressBook, roles: ['SpaAdmin', 'Receptionist'] },
  { to: '/checkout', label: 'Checkout', icon: IconCash, roles: ['SpaAdmin', 'Receptionist'] },
  { to: '/sales', label: 'Sales', icon: IconReceipt, roles: ['SpaAdmin', 'Receptionist'] },
  { to: '/plans', label: 'Memberships', icon: IconTicket, roles: ['SpaAdmin', 'Receptionist'] },
  { to: '/therapists', label: 'Therapists', icon: IconUserHeart, roles: ['SpaAdmin', 'Receptionist'] },
  { to: '/services', label: 'Services', icon: IconMassage, roles: ['SpaAdmin', 'Receptionist'] },
  { to: '/rooms', label: 'Rooms', icon: IconDoor, roles: ['SpaAdmin', 'Receptionist'] },
  { to: '/password', label: 'Change password', icon: IconKey },
  { to: '/status', label: 'System status', icon: IconActivity },
];

export function AppLayout() {
  const [opened, { toggle, close }] = useDisclosure(false);
  const { pathname } = useLocation();
  const { user, signOut } = useAuth();

  return (
    <AppShell
      header={{ height: 60 }}
      navbar={{ width: 240, breakpoint: 'sm', collapsed: { mobile: !opened } }}
      padding="lg"
    >
      <AppShell.Header>
        <Group h="100%" px="md" justify="space-between" wrap="nowrap">
          <Group wrap="nowrap">
            <Burger opened={opened} onClick={toggle} hiddenFrom="sm" size="sm" aria-label="Toggle navigation" />
            <Text fw={700} size="lg">
              SpaFlow
            </Text>
          </Group>
          <Group wrap="nowrap">
            {['SpaAdmin', 'Receptionist'].includes(user.role) && <GlobalSearch />}
            {user.role !== 'SuperAdmin' && <Notifications />}
            <Text size="sm" c="dimmed" visibleFrom="md">
              {[user.firstName, ROLE_LABELS[user.role], user.tenantName].filter(Boolean).join(' · ')}
            </Text>
            <Button variant="default" size="xs" onClick={signOut}>
              Sign out
            </Button>
          </Group>
        </Group>
      </AppShell.Header>
      <AppShell.Navbar p="sm">
        {NAV_ITEMS.filter((item) => !item.roles || item.roles.includes(user.role)).map(({ to, label, icon: Icon }) => (
          <NavLink
            key={to}
            component={Link}
            to={to}
            label={label}
            active={pathname === to}
            leftSection={<Icon size={18} stroke={1.6} />}
            onClick={close}
          />
        ))}
      </AppShell.Navbar>
      <AppShell.Main bg="gray.0">
        <Outlet />
      </AppShell.Main>
    </AppShell>
  );
}
