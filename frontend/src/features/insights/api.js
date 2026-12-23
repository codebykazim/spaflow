import { http } from '../../api/client';

const data = async (request) => (await request).data;
const report = (name) => (params) => data(http.get(`/api/reports/${name}`, { params }));

export const getDashboard = () => data(http.get('/api/dashboard'));
export const getRevenue = report('revenue');
export const getByMethod = report('revenue-by-method');
export const getAppointmentFigures = report('appointments');
export const getPopularServices = report('popular-services');
export const getTherapistFigures = report('therapist-performance');
export const search = (q) => data(http.get('/api/search', { params: { q } }));
export const getNotifications = () => data(http.get('/api/notifications'));
export const markRead = (upToId) => http.post('/api/notifications/read', { upToId });
