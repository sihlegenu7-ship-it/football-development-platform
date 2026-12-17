export default defineNuxtRouteMiddleware((to) => {
  const { isAuthenticated } = useAuth();
  const publicRoutes = ['/login', '/register'];

  let signedIn = isAuthenticated.value;

  // Only the server can see the HttpOnly token. A user cookie without a token (left over from an
  // older login, or the token cookie removed) is not a session: clear it here, because a 401 from
  // an API call made during server rendering never reaches the browser to clear it.
  if (import.meta.server && signedIn && !useCookie('grassroots_token').value) {
    useCookie('grassroots_user', { path: '/', sameSite: 'lax' }).value = null;
    signedIn = false;
  }

  if (publicRoutes.includes(to.path)) {
    if (signedIn) {
      return navigateTo('/');
    }

    return;
  }

  if (!signedIn) {
    return navigateTo(`/login?redirect=${encodeURIComponent(to.fullPath)}`);
  }
});
