import { z } from 'zod';

export const required = (max) => z.string().trim().min(1, 'Required').max(max);
/** Empty input becomes null, which the API reads as "not given". */
export const optional = (max) => z.string().trim().max(max).transform((value) => value || null);
export const optionalEmail = z
  .union([z.literal(''), z.email('Enter a valid email address')])
  .transform((value) => value || null);
export const chosen = z.coerce.number().int().positive('Choose one');
export const wholeNumber = (min, max) =>
  z.coerce.number().int('Whole numbers only').min(min, `At least ${min}`).max(max, `At most ${max}`);
