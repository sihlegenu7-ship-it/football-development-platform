import type { H3Event } from 'h3';

// The API token lives only in an HttpOnly cookie on this site, so page scripts can never read it.
// The Nuxt server attaches it to API calls (see server/api/backend/[...path].ts).
export const TOKEN_COOKIE = 'grassroots_token';

// Who is signed in (id, email, roles) for the header and route guard. Not a secret and not used
// for authorization: the API checks the token on every request.
export const USER_COOKIE = 'grassroots_user';

const UNSAFE_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

export function sessionCookieOptions(expires: Date | undefined, httpOnly: boolean) {
  return {
    httpOnly,
    secure: !import.meta.dev,
    sameSite: 'lax' as const,
    path: '/',
    expires,
  };
}

// The academy an administrator picked in the header (same name as ACADEMY_COOKIE in
// app/composables/useAcademy.ts). Sent to the API as X-Academy-Id; the API ignores it for coaches.
export const ACADEMY_COOKIE = 'grassroots_academy';
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function selectedAcademyId(event: H3Event): string | null {
  const value = getCookie(event, ACADEMY_COOKIE);
  return value && GUID.test(value) ? value : null;
}

export function clearAuthSession(event: H3Event) {
  deleteCookie(event, TOKEN_COOKIE, sessionCookieOptions(undefined, true));
  deleteCookie(event, USER_COOKIE, sessionCookieOptions(undefined, false));
}

// Signing in or out starts from the default academy, so the next person on this browser never
// inherits someone else's choice.
export function clearSelectedAcademy(event: H3Event) {
  deleteCookie(event, ACADEMY_COOKIE, { path: '/', sameSite: 'lax' });
}

// The API address as seen from the Nuxt server.
export function backendBaseUrl(event: H3Event): string {
  const config = useRuntimeConfig(event);
  return String(config.apiInternalBaseUrl || config.public.apiBaseUrl || 'http://localhost:5135');
}

// Builds an API URL on the configured host only, so no request path can redirect the call elsewhere.
export function backendUrl(event: H3Event, path: string, search = ''): URL {
  const url = new URL(backendBaseUrl(event));
  const segments = path.split('/').filter(segment => segment && segment !== '.' && segment !== '..');
  url.pathname = `${url.pathname.replace(/\/$/, '')}/${segments.map(encodeURIComponent).join('/')}`;
  url.search = search;
  return url;
}

// Tells the API who the real client is. Every call reaches the API from this server, so without
// it the API's per-client login limit would treat all users as one client. The API must trust
// X-Forwarded-For only from this server.
export function forwardedClientHeaders(event: H3Event): Record<string, string> {
  const clientAddress = getRequestIP(event, { xForwardedFor: false });
  return clientAddress ? { 'X-Forwarded-For': clientAddress } : {};
}

// Blocks cross-site form posts and scripts on other sites from acting with the session cookie.
// Requests from this site's pages carry a matching Origin header (or Sec-Fetch-Site: same-origin).
export function assertSameOriginForUnsafeMethod(event: H3Event) {
  if (!UNSAFE_METHODS.has(event.method)) {
    return;
  }

  const fetchSite = getRequestHeader(event, 'sec-fetch-site');
  if (fetchSite === 'same-origin') {
    return;
  }

  const origin = getRequestHeader(event, 'origin');
  if (origin && origin === getRequestURL(event).origin) {
    return;
  }

  // Server-side rendering only reads (GET), so a write without these headers is never ours.
  throw createError({ statusCode: 403, data: { message: 'Request blocked: it did not come from this site.' } });
}
