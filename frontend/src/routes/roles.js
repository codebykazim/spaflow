export const ROLE_LABELS = {
  SuperAdmin: 'Super Admin',
  SpaAdmin: 'Spa Admin',
  Receptionist: 'Receptionist',
  Therapist: 'Therapist',
};

const HOMES = { SuperAdmin: '/tenants', SpaAdmin: '/dashboard', Receptionist: '/dashboard', Therapist: '/dashboard' };

export const homeFor = (user) => (user.mustChangePassword ? '/password' : (HOMES[user.role] ?? '/status'));
