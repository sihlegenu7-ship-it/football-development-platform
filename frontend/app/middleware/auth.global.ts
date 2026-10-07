export default defineNuxtRouteMiddleware((to) => {
  const { isAuthenticated } = useAuth();
  const publicRoutes = ['/login', '/register'];

  if (publicRoutes.includes(to.path)) {
    if (isAuthenticated.value) {
      return navigateTo('/');
    }

    return;
  }

  if (!isAuthenticated.value) {
    return navigateTo(`/login?redirect=${encodeURIComponent(to.fullPath)}`);
  }
});
