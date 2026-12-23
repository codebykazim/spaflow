import { http } from './client';

/** The calls every catalogue resource supports. */
export function resourceApi(path) {
  return {
    list: async (params) => (await http.get(path, { params })).data,
    get: async (id) => (await http.get(`${path}/${id}`)).data,
    create: async (values) => (await http.post(path, values)).data,
    update: async (id, values) => {
      await http.put(`${path}/${id}`, values);
    },
    remove: async (id) => {
      await http.delete(`${path}/${id}`);
    },
    // For pickers: the first hundred items as {id, name}.
    options: async (name = (item) => item.name) =>
      (await http.get(path, { params: { pageSize: 100 } })).data.items.map((item) => ({ id: item.id, name: name(item) })),
  };
}
