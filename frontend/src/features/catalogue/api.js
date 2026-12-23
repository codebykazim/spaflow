import { http } from '../../api/client';
import { resourceApi } from '../../api/resource';

export const services = resourceApi('/api/services');
export const rooms = resourceApi('/api/rooms');

export const listCategories = async () => (await http.get('/api/service-categories')).data;
export const addCategory = (name) => http.post('/api/service-categories', { name });
export const listRoomTypes = async () => (await http.get('/api/room-types')).data;
export const addRoomType = (name) => http.post('/api/room-types', { name });
export const setRoomServices = (id, serviceIds) => http.put(`/api/rooms/${id}/services`, { serviceIds });
export const setRoomStatus = (id, status) => http.patch(`/api/rooms/${id}/status`, { status });
