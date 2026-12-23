import { http } from '../../api/client';
import { resourceApi } from '../../api/resource';

export const therapists = resourceApi('/api/therapists');

export const getSchedule = async (id) => (await http.get(`/api/therapists/${id}/schedule`)).data;
export const saveSchedule = (id, week) => http.put(`/api/therapists/${id}/schedule`, week);
export const setServices = (id, serviceIds) => http.put(`/api/therapists/${id}/services`, { serviceIds });
export const addTimeOff = (id, values) => http.post(`/api/therapists/${id}/time-off`, values);
export const removeTimeOff = (id, timeOffId) => http.delete(`/api/therapists/${id}/time-off/${timeOffId}`);
