import { http } from '../../api/client';

export const listUsers = async (params) => (await http.get('/api/users', { params })).data;
export const createUser = async (values) => (await http.post('/api/users', values)).data;
export const setUserStatus = async (id, isActive) => {
  await http.patch(`/api/users/${id}/status`, { isActive });
};
export const resetPassword = async (id) => (await http.post(`/api/users/${id}/reset-password`)).data;
