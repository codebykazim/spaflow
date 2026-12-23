import { http } from '../../api/client';

const data = async (request) => (await request).data;

export { findGuests, listServices } from '../appointments/api';

export const getAppointment = (id) => data(http.get(`/api/appointments/${id}`));
export const listPlans = () => data(http.get('/api/membership-plans'));
export const listPackages = () => data(http.get('/api/packages'));
export const savePlan = (id, values) =>
  id ? http.put(`/api/membership-plans/${id}`, values) : http.post('/api/membership-plans', values);
export const savePackage = (id, values) => (id ? http.put(`/api/packages/${id}`, values) : http.post('/api/packages', values));
export const guestPackages = (id) => data(http.get(`/api/guests/${id}/packages`));
export const guestMemberships = (id) => data(http.get(`/api/guests/${id}/memberships`));

export const quoteSale = (sale) => data(http.post('/api/transactions/quote', sale));
export const createSale = (sale) => data(http.post('/api/transactions', sale));
/** The same key on a retry means the guest cannot be charged twice. */
export const paySale = (id, payment, key) =>
  data(http.post(`/api/transactions/${id}/pay`, payment, { headers: { 'Idempotency-Key': key } }));
export const listSales = (params) => data(http.get('/api/transactions', { params }));
export const getReceipt = (id) => data(http.get(`/api/transactions/${id}/receipt`));
export const cancelSale = (id) => http.post(`/api/transactions/${id}/cancel`);
export const refundSale = (id) => http.post(`/api/transactions/${id}/refund`);
