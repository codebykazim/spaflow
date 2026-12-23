import { z } from 'zod';

const name = z.string().trim().min(1, 'Required').max(80);

export const userSchema = z.object({
  firstName: name,
  lastName: name,
  email: z.email('Enter a valid email address'),
  role: z.enum(['SpaAdmin', 'Receptionist', 'Therapist']),
});
