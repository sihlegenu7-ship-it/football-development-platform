import type { AuthLoginResponse } from '~/types/api';

// Signs in against the API and keeps the token in an HttpOnly cookie. The browser receives only
// the user details, never the token.
export default defineEventHandler(async (event) => {
  assertSameOriginForUnsafeMethod(event);

  const body = await readBody<{ email?: string; password?: string }>(event);

  let response;
  try {
    response = await $fetch.raw<AuthLoginResponse>(backendUrl(event, 'api/auth/login').toString(), {
      method: 'POST',
      body: { email: body?.email ?? '', password: body?.password ?? '' },
      headers: forwardedClientHeaders(event),
      retry: 0,
      ignoreResponseError: true,
    });
  } catch {
    setResponseStatus(event, 502);
    return { message: 'The sign-in service could not be reached. Please try again shortly.' };
  }

  if (!response.ok || !response._data?.token) {
    // Pass the API's status and message through (401 wrong credentials, 429 too many attempts).
    const status = response.ok ? 502 : response.status;
    setResponseStatus(event, status);
    const data = response._data as unknown as { message?: string } | undefined;
    const fallback = status === 401
      ? 'Invalid email or password.'
      : 'Unable to sign in right now. Please try again.';
    return { message: data?.message || fallback };
  }

  const session = response._data;
  const expires = new Date(session.expiresAt);
  const user = {
    id: session.user.id,
    email: session.user.email,
    username: session.user.username,
    roles: session.user.roles ?? [],
  };

  clearSelectedAcademy(event);
  setCookie(event, TOKEN_COOKIE, session.token, sessionCookieOptions(expires, true));
  setCookie(event, USER_COOKIE, JSON.stringify(user), sessionCookieOptions(expires, false));

  return { user, expiresAt: session.expiresAt };
});
