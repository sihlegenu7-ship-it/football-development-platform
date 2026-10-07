import type { AuthLoginResponse, AuthRegisterRequest, AuthRegisterResponse, AuthUser } from '~/types/api';

export function useAuth() {
  const isSecureCookie = import.meta.env.PROD;

  const token = useCookie<string | null>('grassroots_token', {
    default: () => null,
    sameSite: 'lax',
    secure: isSecureCookie,
  });

  const user = useCookie<AuthUser | null>('grassroots_user', {
    default: () => null,
    sameSite: 'lax',
    secure: isSecureCookie,
  });

  const roles = computed<string[]>(() => {
    const values = [
      ...(user.value?.roles ?? []),
      ...extractRolesFromToken(token.value),
    ].filter((role): role is string => Boolean(role));

    return [...new Set(values)];
  });

  const role = computed<string | null>(() => roles.value[0] ?? null);
  const isAuthenticated = computed(() => Boolean(token.value));

  const setSession = (session: AuthLoginResponse) => {
    token.value = session.token;
    user.value = {
      id: session.user.id,
      email: session.user.email,
      username: session.user.username,
      roles: session.user.roles ?? [],
    };
  };

  const login = async (credentials: { email: string; password: string }) => {
    const { apiBaseUrl } = useBackendConfig();
    const response = await $fetch<AuthLoginResponse>(`${apiBaseUrl}/api/auth/login`, {
      method: 'POST',
      body: {
        email: credentials.email.trim(),
        password: credentials.password,
      },
      retry: 0,
    });

    setSession(response);
    return response;
  };

  const register = async (payload: AuthRegisterRequest) => {
    const { apiBaseUrl } = useBackendConfig();

    const response = await $fetch<AuthRegisterResponse>(`${apiBaseUrl}/api/auth/register`, {
      method: 'POST',
      body: {
        email: payload.email.trim(),
        password: payload.password,
        role: payload.role ?? 'Coach',
      },
      retry: 0,
    });

    return response;
  };

  const logout = () => {
    token.value = null;
    user.value = null;
  };

  return {
    token,
    user,
    roles,
    role,
    isAuthenticated,
    setSession,
    login,
    register,
    logout,
  };
}

function extractRolesFromToken(tokenValue: string | null): string[] {
  if (!tokenValue) {
    return [];
  }

  try {
    const segments = tokenValue.split('.');
    if (segments.length < 2) {
      return [];
    }

    const payload = segments[1].replace(/-/g, '+').replace(/_/g, '/');
    const normalized = payload.padEnd(payload.length + ((4 - (payload.length % 4)) % 4), '=');
    const decoded = JSON.parse(atob(normalized));

    const claims = [
      decoded.role,
      decoded.roles,
      decoded['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'],
    ];

    const values: string[] = [];
    for (const claim of claims) {
      if (Array.isArray(claim)) {
        values.push(...claim.filter((value): value is string => typeof value === 'string'));
      } else if (typeof claim === 'string') {
        values.push(claim);
      }
    }

    return values;
  } catch {
    return [];
  }
}
