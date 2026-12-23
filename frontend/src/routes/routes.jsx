import { ChangePasswordPage } from '../features/auth/ChangePasswordPage';
import { SchedulePage } from '../features/appointments/SchedulePage';
import { DashboardPage } from '../features/insights/DashboardPage';
import { ReportsPage } from '../features/insights/ReportsPage';
import { LoginPage } from '../features/auth/LoginPage';
import { RoomsPage } from '../features/catalogue/RoomsPage';
import { ServicesPage } from '../features/catalogue/ServicesPage';
import { GuestsPage } from '../features/guests/GuestsPage';
import { TherapistPage } from '../features/therapists/TherapistPage';
import { TherapistsPage } from '../features/therapists/TherapistsPage';
import { TenantsPage } from '../features/platform/TenantsPage';
import { CheckoutPage } from '../features/sales/CheckoutPage';
import { PlansPage } from '../features/sales/PlansPage';
import { SalesPage } from '../features/sales/SalesPage';
import { SystemStatusPage } from '../features/system/SystemStatusPage';
import { UsersPage } from '../features/users/UsersPage';
import { AppLayout } from '../layouts/AppLayout';
import { Home, RequireAuth, RequireRole } from './guards';

export const routes = [
  { path: '/login', element: <LoginPage /> },
  {
    element: <RequireAuth />,
    children: [
      {
        element: <AppLayout />,
        children: [
          { path: '/status', element: <SystemStatusPage /> },
          { path: '/password', element: <ChangePasswordPage /> },
          {
            element: <RequireRole roles={['SpaAdmin', 'Receptionist', 'Therapist']} />,
            children: [
              { path: '/dashboard', element: <DashboardPage /> },
              { path: '/schedule', element: <SchedulePage /> },
            ],
          },
          {
            element: <RequireRole roles={['SpaAdmin']} />,
            children: [
              { path: '/users', element: <UsersPage /> },
              { path: '/reports', element: <ReportsPage /> },
            ],
          },
          { element: <RequireRole roles={['SuperAdmin']} />, children: [{ path: '/tenants', element: <TenantsPage /> }] },
          {
            element: <RequireRole roles={['SpaAdmin', 'Receptionist']} />,
            children: [
              { path: '/checkout', element: <CheckoutPage /> },
              { path: '/sales', element: <SalesPage /> },
              { path: '/plans', element: <PlansPage /> },
              { path: '/guests', element: <GuestsPage /> },
              { path: '/therapists', element: <TherapistsPage /> },
              { path: '/therapists/:id', element: <TherapistPage /> },
              { path: '/services', element: <ServicesPage /> },
              { path: '/rooms', element: <RoomsPage /> },
            ],
          },
          { path: '*', element: <Home /> },
        ],
      },
    ],
  },
];
