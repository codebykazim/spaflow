import { useSearchParams } from 'react-router';

/**
 * Page and search live in the URL, so a view can be bookmarked and survives a reload.
 * flushSync: without it the screen can lag behind the URL, and a controlled input shows the old value.
 */
export function useListParams() {
  const [params, setParams] = useSearchParams();
  const page = Math.max(Number(params.get('page')) || 1, 1);
  const search = params.get('search') ?? '';

  return {
    page,
    search,
    setPage: (next) => setParams({ ...(search && { search }), page: String(next) }, { flushSync: true }),
    setSearch: (next) => setParams(next ? { search: next } : {}, { replace: true, flushSync: true }),
  };
}
