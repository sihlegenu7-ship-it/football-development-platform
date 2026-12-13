import type {
  AcademySummary,
  ApiHealthResponse,
  ApiOverviewResponse,
  ApiValidationError,
  AttendanceStatisticsSummary,
  CoachSummary,
  CreateMatchRequest,
  CreateTrainingSessionRequest,
  MatchSummary,
  PlayerProfileResponse,
  PlayerSummary,
  RecordTrainingAttendanceRequest,
  TeamSummary,
  TrainingAttendanceRecord,
  TrainingAttendanceRow,
  TrainingSessionSummary,
  UpdateTrainingSessionRequest,
} from '~/types/api';
import { useAuth } from '~/composables/useAuth';

function withAuthHeaders(options: Record<string, unknown> = {}): Record<string, unknown> {
  const { token } = useAuth();
  const headers = new Headers(options.headers as HeadersInit | undefined);

  if (token.value && !headers.has('Authorization')) {
    headers.set('Authorization', `Bearer ${token.value}`);
  }

  return {
    ...options,
    headers,
  };
}

export async function fetchApiHealth(): Promise<ApiHealthResponse> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<ApiHealthResponse>(`${apiBaseUrl}/health`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchTrainingSessions(teamId?: string): Promise<TrainingSessionSummary[]> {
  const { apiBaseUrl } = useBackendConfig();
  const query = teamId ? `?teamId=${teamId}` : '';

  return await $fetch<TrainingSessionSummary[]>(`${apiBaseUrl}/api/training/sessions${query}`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchTrainingAttendance(sessionId: string): Promise<TrainingAttendanceRow[]> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<TrainingAttendanceRow[]>(`${apiBaseUrl}/api/training/${sessionId}/attendance`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function createTrainingSession(payload: CreateTrainingSessionRequest): Promise<TrainingSessionSummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<TrainingSessionSummary>(`${apiBaseUrl}/api/training/sessions`, withAuthHeaders({
    method: 'POST',
    body: payload,
    retry: 0,
  }));
}

export async function updateTrainingSession(sessionId: string, payload: UpdateTrainingSessionRequest): Promise<TrainingSessionSummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<TrainingSessionSummary>(`${apiBaseUrl}/api/training/sessions/${sessionId}`, withAuthHeaders({
    method: 'PUT',
    body: payload,
    retry: 0,
  }));
}

export async function recordTrainingAttendance(payload: RecordTrainingAttendanceRequest): Promise<TrainingAttendanceRecord> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<TrainingAttendanceRecord>(`${apiBaseUrl}/api/training/attendance`, withAuthHeaders({
    method: 'POST',
    body: payload,
    retry: 0,
  }));
}

// Turns API failures into readable text: field errors from 400 responses, and
// clear messages for 401/403/404 instead of the raw fetch error.
export function describeApiError(error: unknown, fallback: string): string {
  const failure = error as { statusCode?: number; data?: ApiValidationError } | null;
  const fieldErrors = Object.values(failure?.data?.errors ?? {}).flat();

  if (fieldErrors.length) {
    return fieldErrors.join(' ');
  }

  switch (failure?.statusCode) {
    case 401:
      return 'Your session has expired. Please sign in again.';
    case 403:
      return 'You do not have permission to do this. Coaches can only manage training for teams they coach.';
    case 404:
      return failure.data?.message ?? 'The requested record was not found.';
    default:
      return failure?.data?.message ?? fallback;
  }
}

export async function fetchPlayerAttendanceSummary(playerId: string): Promise<AttendanceStatisticsSummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<AttendanceStatisticsSummary>(`${apiBaseUrl}/api/attendance/player/${playerId}`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchTeamAttendanceSummary(teamId: string): Promise<AttendanceStatisticsSummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<AttendanceStatisticsSummary>(`${apiBaseUrl}/api/attendance/team/${teamId}`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

// The single academy this platform manages.
export async function fetchAcademy(): Promise<AcademySummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<AcademySummary>(`${apiBaseUrl}/api/academy`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchApiOverview(): Promise<ApiOverviewResponse> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<ApiOverviewResponse>(`${apiBaseUrl}/api/overview`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchPlayers(): Promise<PlayerSummary[]> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<PlayerSummary[]>(`${apiBaseUrl}/api/players`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchTeams(): Promise<TeamSummary[]> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<TeamSummary[]>(`${apiBaseUrl}/api/teams`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchCoaches(): Promise<CoachSummary[]> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<CoachSummary[]>(`${apiBaseUrl}/api/coaches`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchPlayerProfile(playerId: string): Promise<PlayerProfileResponse> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<PlayerProfileResponse>(`${apiBaseUrl}/api/players/${playerId}/profile`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function fetchMatches(teamId?: string): Promise<MatchSummary[]> {
  const { apiBaseUrl } = useBackendConfig();
  const query = teamId ? `?teamId=${teamId}` : '';

  return await $fetch<MatchSummary[]>(`${apiBaseUrl}/api/matches${query}`, withAuthHeaders({
    method: 'GET',
    retry: 0,
  }));
}

export async function createMatch(payload: CreateMatchRequest): Promise<MatchSummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<MatchSummary>(`${apiBaseUrl}/api/matches`, withAuthHeaders({
    method: 'POST',
    body: payload,
    retry: 0,
  }));
}

export async function updateMatch(matchId: string, payload: CreateMatchRequest): Promise<MatchSummary> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<MatchSummary>(`${apiBaseUrl}/api/matches/${matchId}`, withAuthHeaders({
    method: 'PUT',
    body: payload,
    retry: 0,
  }));
}

export async function deleteMatch(matchId: string): Promise<{ message: string }> {
  const { apiBaseUrl } = useBackendConfig();

  return await $fetch<{ message: string }>(`${apiBaseUrl}/api/matches/${matchId}`, withAuthHeaders({
    method: 'DELETE',
    retry: 0,
  }));
}
