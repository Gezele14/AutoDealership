const DEFAULT_API_BASE_URL = 'http://localhost:5000';
const CSRF_COOKIE_NAME = 'XSRF-TOKEN';
const CSRF_HEADER_NAME = 'X-XSRF-TOKEN';
const UNSAFE_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

// Access token is kept strictly in memory (never in localStorage or sessionStorage).
let inMemoryAccessToken: string | null = null;
let refreshHandler: (() => Promise<string | null>) | null = null;

export function setAccessToken(token: string | null): void {
  inMemoryAccessToken = token;
}

export function getAccessToken(): string | null {
  return inMemoryAccessToken;
}

export function clearAccessToken(): void {
  inMemoryAccessToken = null;
}

export function setRefreshHandler(handler: (() => Promise<string | null>) | null): void {
  refreshHandler = handler;
}

export function readCookie(name: string, cookieSource: string = document.cookie): string | null {
  const escaped = name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const match = cookieSource.match(new RegExp(`(?:^|;\\s*)${escaped}=([^;]*)`));
  return match ? decodeURIComponent(match[1]) : null;
}

export function getApiBaseUrl(): string {
  const configured = import.meta.env.VITE_API_BASE_URL as string | undefined;
  return (configured && configured.trim().length > 0 ? configured : DEFAULT_API_BASE_URL).replace(/\/+$/, '');
}

export interface ApiRequestOptions extends RequestInit {
  skipAuthRetry?: boolean;
}

export async function apiFetch(path: string, options: ApiRequestOptions = {}): Promise<Response> {
  const { skipAuthRetry = false, headers: initHeaders, method = 'GET', ...rest } = options;
  const normalizedMethod = method.toUpperCase();
  const headers = new Headers(initHeaders);

  if (inMemoryAccessToken && !headers.has('Authorization')) {
    headers.set('Authorization', `Bearer ${inMemoryAccessToken}`);
  }

  if (UNSAFE_METHODS.has(normalizedMethod) && !headers.has(CSRF_HEADER_NAME)) {
    const csrfToken = readCookie(CSRF_COOKIE_NAME);
    if (csrfToken) {
      headers.set(CSRF_HEADER_NAME, csrfToken);
    }
  }

  const url = path.startsWith('http') ? path : `${getApiBaseUrl()}${path.startsWith('/') ? '' : '/'}${path}`;

  const response = await fetch(url, {
    ...rest,
    method: normalizedMethod,
    headers,
    credentials: 'include',
  });

  if (response.status === 401 && !skipAuthRetry && refreshHandler) {
    const refreshedToken = await refreshHandler();
    if (refreshedToken) {
      setAccessToken(refreshedToken);
      return apiFetch(path, { ...options, skipAuthRetry: true });
    }
  }

  return response;
}
