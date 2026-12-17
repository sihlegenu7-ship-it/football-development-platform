import { fetchAcademies, fetchAcademy } from '~/services/apiService';

// Cookie holding the academy an administrator picked. The site's server sends it to the API as
// X-Academy-Id (server/api/backend). The API ignores it for coaches, who always work in their own
// academy, so it is a preference, not a permission.
export const ACADEMY_COOKIE = 'grassroots_academy';

// The academy being worked in, its photos and colour, and (for administrators) every academy for
// the switcher in the header.
export function useAcademy() {
  const { isAuthenticated, roles } = useAuth();
  const isAdministrator = computed(() => roles.value.includes('Administrator'));

  const { data: current, refresh: refreshCurrent } = useAsyncData(
    'current-academy',
    () => (isAuthenticated.value ? fetchAcademy().catch(() => null) : Promise.resolve(null)),
    { watch: [isAuthenticated] },
  );

  const { data: academies } = useAsyncData(
    'academy-list',
    () => (isAuthenticated.value && isAdministrator.value ? fetchAcademies().catch(() => []) : Promise.resolve([])),
    { watch: [isAuthenticated, isAdministrator], default: () => [] },
  );

  const content = computed(() => academyContentFor(current.value));
  const accentStyle = computed(() => academyAccentStyle(current.value));

  // Switching reloads the app so every page fetches the new academy's records; nothing from the
  // previous academy stays on screen.
  function selectAcademy(academyId: string) {
    if (!import.meta.client || academyId === current.value?.id) {
      return;
    }
    const maxAge = 60 * 60 * 24 * 365;
    document.cookie = `${ACADEMY_COOKIE}=${encodeURIComponent(academyId)}; Path=/; Max-Age=${maxAge}; SameSite=Lax`;
    window.location.reload();
  }

  return { current, academies, content, accentStyle, isAdministrator, selectAcademy, refreshCurrent };
}
