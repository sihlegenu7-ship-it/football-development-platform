// Removes both session cookies. The token cookie is HttpOnly, so only the server can clear it.
export default defineEventHandler((event) => {
  assertSameOriginForUnsafeMethod(event);
  clearAuthSession(event);
  clearSelectedAcademy(event);
  return { message: 'Signed out.' };
});
