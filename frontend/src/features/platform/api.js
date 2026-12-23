import { http } from '../../api/client';

export const listTenants = async (params) => (await http.get('/api/platform/tenants', { params })).data;
export const createTenant = async (values) => (await http.post('/api/platform/tenants', values)).data;
export const setTenantStatus = async (id, status) => {
  await http.patch(`/api/platform/tenants/${id}/status`, { status });
};
