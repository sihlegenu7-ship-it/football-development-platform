import type { ApiHealthResponse, ApiOverviewResponse, PlayerSummary } from '~/types/api';

export async function fetchApiHealth(): Promise<ApiHealthResponse> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<ApiHealthResponse>(`${apiBaseUrl}/health`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchApiOverview(): Promise<ApiOverviewResponse> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<ApiOverviewResponse>(`${apiBaseUrl}/api/overview`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchPlayers(): Promise<PlayerSummary[]> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<PlayerSummary[]>(`${apiBaseUrl}/api/players`, {
    method: 'GET',
    retry: 0,
  });
}
