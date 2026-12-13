import type { PageQuery } from './types';

/** Serialize list query params. Omits empty strings and undefined. Never put PII/secrets here. */
export function toSearchParams(
  query: Record<string, string | number | boolean | undefined | null>,
): URLSearchParams {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === null || value === '') continue;
    params.set(key, String(value));
  }
  return params;
}

export function pageParams(query: PageQuery): Record<string, string | number | undefined> {
  return {
    page: query.page ?? 1,
    size: query.size ?? 25,
    q: query.q,
    sort: query.sort,
  };
}

/** Parse shareable filter state from the current URL (non-sensitive keys only). */
export function readQueryState<T extends Record<string, string>>(
  search: string,
  keys: (keyof T & string)[],
  defaults: T,
): T {
  const params = new URLSearchParams(search.startsWith('?') ? search.slice(1) : search);
  const result = { ...defaults };
  for (const key of keys) {
    const v = params.get(key);
    if (v !== null) {
      (result as Record<string, string>)[key] = v;
    }
  }
  return result;
}

export function writeQueryState(
  current: URLSearchParams,
  values: Record<string, string | undefined>,
): URLSearchParams {
  const next = new URLSearchParams(current);
  for (const [key, value] of Object.entries(values)) {
    if (value === undefined || value === '') next.delete(key);
    else next.set(key, value);
  }
  return next;
}
