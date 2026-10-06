import type {
  ApiHealthResponse,
  AttendanceStatisticsSummary,
  PlayerProfileResponse,
  TrainingAttendanceRow,
  TrainingSessionSummary,
} from '~/types/api';

export async function fetchApiHealth(): Promise<ApiHealthResponse> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<ApiHealthResponse>(`${apiBaseUrl}/health`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchTrainingSessions(teamId?: string): Promise<TrainingSessionSummary[]> {
  const { apiBaseUrl } = useBackendConfig();
  const query = teamId ? `?teamId=${teamId}` : '';

  return await $fetch<TrainingSessionSummary[]>(`${apiBaseUrl}/api/training/sessions${query}`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchTrainingAttendance(sessionId: string): Promise<TrainingAttendanceRow[]> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<TrainingAttendanceRow[]>(`${apiBaseUrl}/api/training/${sessionId}/attendance`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchPlayerAttendanceSummary(playerId: string): Promise<AttendanceStatisticsSummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<AttendanceStatisticsSummary>(`${apiBaseUrl}/api/attendance/player/${playerId}`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchTeamAttendanceSummary(teamId: string): Promise<AttendanceStatisticsSummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<AttendanceStatisticsSummary>(`${apiBaseUrl}/api/attendance/team/${teamId}`, {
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

export async function fetchPlayerProfile(playerId: string): Promise<PlayerProfileResponse> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<PlayerProfileResponse>(`${apiBaseUrl}/api/players/${playerId}/profile`, {
    method: 'GET',
    retry: 0,
  });
}
