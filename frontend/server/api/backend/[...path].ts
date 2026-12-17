// Forwards the site's API calls to the backend, adding the token from the HttpOnly cookie.
// Pages call /api/backend/<api path>, for example /api/backend/api/players.
const ALLOWED_PREFIXES = ['api/', 'health'];

// The browser-to-Nuxt hop carries the session cookie; it must not travel further.
const FORWARDED_REQUEST_HEADERS = ['accept', 'content-type'];
const RETURNED_RESPONSE_HEADERS = ['content-type', 'cache-control'];

export default defineEventHandler(async (event) => {
  assertSameOriginForUnsafeMethod(event);

  const path = getRouterParam(event, 'path') ?? '';
  if (!ALLOWED_PREFIXES.some(prefix => path === prefix || path.startsWith(prefix))) {
    throw createError({ statusCode: 404, data: { message: 'Not found.' } });
  }

  const headers = new Headers(forwardedClientHeaders(event));
  for (const name of FORWARDED_REQUEST_HEADERS) {
    const value = getRequestHeader(event, name);
    if (value) {
      headers.set(name, value);
    }
  }

  const token = getCookie(event, TOKEN_COOKIE);
  if (token) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  const academyId = selectedAcademyId(event);
  if (academyId) {
    headers.set('X-Academy-Id', academyId);
  }

  const hasBody = !['GET', 'HEAD'].includes(event.method);
  const target = backendUrl(event, path, getRequestURL(event).search);

  let response: Response;
  try {
    response = await fetch(target, {
      method: event.method,
      headers,
      body: hasBody ? await readRawBody(event, false) : undefined,
      redirect: 'manual',
    });
  } catch {
    throw createError({ statusCode: 502, data: { message: 'The API could not be reached. Please try again shortly.' } });
  }

  // An expired, revoked or missing token: end the session so the next page load returns to
  // sign-in. Cleared even with no token cookie, so a leftover user cookie cannot keep the route
  // guard thinking someone is signed in (which would bounce /login back to / in a loop).
  if (response.status === 401) {
    clearAuthSession(event);
  }

  setResponseStatus(event, response.status);
  for (const name of RETURNED_RESPONSE_HEADERS) {
    const value = response.headers.get(name);
    if (value) {
      setResponseHeader(event, name, value);
    }
  }

  if (response.status === 204 || event.method === 'HEAD') {
    return null;
  }

  return new Uint8Array(await response.arrayBuffer());
});
