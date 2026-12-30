import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  apiFetch,
  clearAccessToken,
  getAccessToken,
  setAccessToken,
  setRefreshHandler,
} from '@/shared/api/httpClient';

describe('httpClient', () => {
  afterEach(() => {
    clearAccessToken();
    setRefreshHandler(null);
    document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/';
    vi.restoreAllMocks();
  });

  it('keeps access token strictly in memory without touching localStorage', () => {
    const setItemSpy = vi.fn();
    vi.stubGlobal('localStorage', { setItem: setItemSpy, getItem: vi.fn(), removeItem: vi.fn(), clear: vi.fn() });

    setAccessToken('memory-only-jwt');

    expect(getAccessToken()).toBe('memory-only-jwt');
    expect(setItemSpy).not.toHaveBeenCalled();
  });

  it('attaches credentials include, Authorization header, and X-XSRF-TOKEN on POST', async () => {
    setAccessToken('test-token');
    document.cookie = 'XSRF-TOKEN=csrf-secret-value; path=/';

    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 200 }));
    vi.stubGlobal('fetch', fetchMock);

    await apiFetch('/api/auth/refresh', { method: 'POST' });

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    const headers = init.headers as Headers;

    expect(init.credentials).toBe('include');
    expect(headers.get('Authorization')).toBe('Bearer test-token');
    expect(headers.get('X-XSRF-TOKEN')).toBe('csrf-secret-value');
  });
});
