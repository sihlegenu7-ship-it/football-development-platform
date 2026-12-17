import type { AuthUser, SessionLoginResponse } from '~/types/api';

// Accounts are created by administrators (POST /api/auth/users); public registration is disabled
// in the API, so there is no register call here.

// The API token is kept in an HttpOnly cookie that only the Nuxt server can read (see
// server/api/session). This composable sees only who is signed in, from a readable cookie the
// server sets alongside it with the same expiry.
export function useAuth() {
  const user = useCookie<AuthUser | null>('grassroots_user', {
    default: () => null,
    readonly: true,
  });

  const roles = computed<string[]>(() => [...new Set((user.value?.roles ?? []).filter(Boolean))]);
  const role = computed<string | null>(() => roles.value[0] ?? null);
  const isAuthenticated = computed(() => Boolean(user.value?.id));

  const login = async (credentials: { email: string; password: string }) => {
    const response = await $fetch<SessionLoginResponse>('/api/session/login', {
      method: 'POST',
      body: {
        email: credentials.email.trim(),
        password: credentials.password,
      },
      retry: 0,
    });

    refreshCookie('grassroots_user');
    return response;
  };

  const logout = async () => {
    try {
      await $fetch('/api/session/logout', { method: 'POST', retry: 0 });
    } finally {
      refreshCookie('grassroots_user');
    }
  };

  return {
    user,
    roles,
    role,
    isAuthenticated,
    login,
    logout,
  };
}
