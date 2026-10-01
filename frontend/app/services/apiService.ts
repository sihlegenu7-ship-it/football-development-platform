import type { ApiHealthResponse } from '~/types/api';

export async function fetchApiHealth(): Promise<ApiHealthResponse> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<ApiHealthResponse>(`${apiBaseUrl}/health`, {
    method: 'GET',
    retry: 0,
  });
}
