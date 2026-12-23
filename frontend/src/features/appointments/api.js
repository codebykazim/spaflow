import { http } from '../../api/client';
import { resourceApi } from '../../api/resource';

const data = async (request) => (await request).data;

export const listAppointments = (params) => data(http.get('/api/appointments', { params }));
export const listSlots = (params) => data(http.get('/api/appointments/availability', { params }));
export const book = (values) => data(http.post('/api/appointments', values));
export const reschedule = (id, values) => data(http.post(`/api/appointments/${id}/reschedule`, values));
export const changeStatus = (id, values) => data(http.patch(`/api/appointments/${id}/status`, values));

const person = (item) => `${item.firstName} ${item.lastName}`;
export const findGuests = async (search) =>
  (await data(http.get('/api/guests', { params: { search: search || undefined, pageSize: 20 } }))).items.map((g) => ({
    id: g.id,
    name: `${person(g)} (${g.phone})`,
  }));
export const listServices = () => resourceApi('/api/services').options();
export const listTherapists = () => resourceApi('/api/therapists').options(person);
export const listRooms = () => resourceApi('/api/rooms').options();
