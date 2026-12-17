import type {
  AcademySummary,
  ApiHealthResponse,
  ApiOverviewResponse,
  ApiValidationError,
  AttendanceStatisticsSummary,
  CoachSummary,
  CreateMatchRequest,
  CreatePlayerRequest,
  PlayerGuardian,
  PlayerMatchStats,
  SavePlayerMatchStatsRequest,
  SaveAcademyRequest,
  SaveCoachRequest,
  SavePlayerGuardianRequest,
  SaveTeamRequest,
  CreateTrainingSessionRequest,
  UpdatePlayerRequest,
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

// Every API call goes through this site's server (server/api/backend), which adds the token from
// the HttpOnly session cookie. During server-side rendering, useRequestFetch forwards the
// visitor's cookies to that route. Call it before any await, while the Nuxt context is available.
function apiFetch<T>(path: string, options: Parameters<typeof $fetch>[1] = {}): Promise<T> {
  const request = useRequestFetch();
  return request<T>(`/api/backend${path}`, {
    retry: 0,
    ...options,
    onResponseError({ response }) {
      // The server has already cleared an expired session's cookies. A full page load to the
      // sign-in page re-reads them, so the header and route guard see the user as signed out.
      // (window.location, not the router: this can run after an await, outside the Nuxt context.)
      if (import.meta.client && response.status === 401) {
        const { pathname, search } = window.location;
        if (pathname !== '/login') {
          window.location.assign(`/login?redirect=${encodeURIComponent(pathname + search)}`);
        }
      }
    },
  }) as Promise<T>;
}

export async function fetchApiHealth(): Promise<ApiHealthResponse> {
  return await apiFetch<ApiHealthResponse>(`/health`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchTrainingSessions(teamId?: string): Promise<TrainingSessionSummary[]> {
  const query = teamId ? `?teamId=${teamId}` : '';

  return await apiFetch<TrainingSessionSummary[]>(`/api/training/sessions${query}`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchTrainingAttendance(sessionId: string): Promise<TrainingAttendanceRow[]> {
  return await apiFetch<TrainingAttendanceRow[]>(`/api/training/${sessionId}/attendance`, {
    method: 'GET',
    retry: 0,
  });
}

export async function createTrainingSession(payload: CreateTrainingSessionRequest): Promise<TrainingSessionSummary> {
  return await apiFetch<TrainingSessionSummary>(`/api/training/sessions`, {
    method: 'POST',
    body: payload,
    retry: 0,
  });
}

export async function fetchTrainingSession(sessionId: string): Promise<TrainingSessionSummary> {
  return await apiFetch<TrainingSessionSummary>(`/api/training/sessions/${sessionId}`, { method: 'GET', retry: 0 });
}

export async function updateTrainingSession(sessionId: string, payload: UpdateTrainingSessionRequest): Promise<TrainingSessionSummary> {
  return await apiFetch<TrainingSessionSummary>(`/api/training/sessions/${sessionId}`, {
    method: 'PUT',
    body: payload,
    retry: 0,
  });
}

export async function recordTrainingAttendance(payload: RecordTrainingAttendanceRequest): Promise<TrainingAttendanceRecord> {
  return await apiFetch<TrainingAttendanceRecord>(`/api/training/attendance`, {
    method: 'POST',
    body: payload,
    retry: 0,
  });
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
      return 'You do not have permission to do this. Coaches can only make changes for the teams they coach.';
    case 404:
      return failure.data?.message ?? 'The requested record was not found.';
    default:
      return failure?.data?.message ?? fallback;
  }
}

export async function fetchPlayerAttendanceSummary(playerId: string): Promise<AttendanceStatisticsSummary> {
  return await apiFetch<AttendanceStatisticsSummary>(`/api/attendance/player/${playerId}`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchTeamAttendanceSummary(teamId: string): Promise<AttendanceStatisticsSummary> {
  return await apiFetch<AttendanceStatisticsSummary>(`/api/attendance/team/${teamId}`, {
    method: 'GET',
    retry: 0,
  });
}

// The academy you are working in: a coach's own, or the one an administrator picked in the header.
export async function fetchAcademy(): Promise<AcademySummary> {
  return await apiFetch<AcademySummary>(`/api/academy`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchApiOverview(): Promise<ApiOverviewResponse> {
  return await apiFetch<ApiOverviewResponse>(`/api/overview`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchPlayers(): Promise<PlayerSummary[]> {
  return await apiFetch<PlayerSummary[]>(`/api/players`, {
    method: 'GET',
    retry: 0,
  });
}

export async function createPlayer(payload: CreatePlayerRequest): Promise<PlayerSummary> {
  return await apiFetch<PlayerSummary>(`/api/players`, {
    method: 'POST',
    body: payload,
    retry: 0,
  });
}

// Name, preferred foot and date of birth only; the team changes through assignPlayerTeam.
export async function updatePlayer(playerId: string, payload: UpdatePlayerRequest): Promise<PlayerSummary> {
  return await apiFetch<PlayerSummary>(`/api/players/${playerId}`, {
    method: 'PUT',
    body: payload,
    retry: 0,
  });
}

// Moves a player to another team. The API has no "remove from team".
export async function assignPlayerTeam(playerId: string, teamId: string): Promise<PlayerSummary> {
  return await apiFetch<PlayerSummary>(`/api/players/${playerId}/team`, {
    method: 'POST',
    body: { teamId },
    retry: 0,
  });
}

// One-way for now: the API has no reactivation.
export async function deactivatePlayer(playerId: string): Promise<PlayerSummary> {
  return await apiFetch<PlayerSummary>(`/api/players/${playerId}/deactivate`, {
    method: 'POST',
    retry: 0,
  });
}

export async function fetchTeams(): Promise<TeamSummary[]> {
  return await apiFetch<TeamSummary[]>(`/api/teams`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchCoaches(): Promise<CoachSummary[]> {
  return await apiFetch<CoachSummary[]>(`/api/coaches`, {
    method: 'GET',
    retry: 0,
  });
}

// Every academy on the platform for administrators (the academy switcher); a coach gets their own.
export async function fetchAcademies(): Promise<AcademySummary[]> {
  return await apiFetch<AcademySummary[]>(`/api/academies`, { method: 'GET', retry: 0 });
}

// Administrators only.
export async function createAcademy(payload: SaveAcademyRequest): Promise<AcademySummary> {
  return await apiFetch<AcademySummary>(`/api/academies`, { method: 'POST', body: payload, retry: 0 });
}

// Administrators only.
export async function updateAcademy(academyId: string, payload: SaveAcademyRequest): Promise<AcademySummary> {
  return await apiFetch<AcademySummary>(`/api/academies/${academyId}`, { method: 'PUT', body: payload, retry: 0 });
}

// Undoes a deactivation. The player rejoins their old team if it is still active.
export async function reactivatePlayer(playerId: string): Promise<PlayerSummary> {
  return await apiFetch<PlayerSummary>(`/api/players/${playerId}/reactivate`, { method: 'POST', retry: 0 });
}

// Match stats on a player's profile. Anyone signed in can read them; saving and removing need
// an administrator or the player's own coach (403 otherwise).
export async function fetchPlayerMatchStats(playerId: string): Promise<PlayerMatchStats> {
  return await apiFetch<PlayerMatchStats>(`/api/players/${playerId}/match-stats`, { method: 'GET', retry: 0 });
}

export async function savePlayerMatchStats(playerId: string, matchId: string, payload: SavePlayerMatchStatsRequest): Promise<void> {
  await apiFetch(`/api/players/${playerId}/match-stats/${matchId}`, { method: 'PUT', body: payload, retry: 0 });
}

export async function deletePlayerMatchStats(playerId: string, matchId: string): Promise<void> {
  await apiFetch(`/api/players/${playerId}/match-stats/${matchId}`, { method: 'DELETE', retry: 0 });
}

// Guardian details: 403 for anyone but an administrator or the player's own coach.
export async function fetchPlayerGuardian(playerId: string): Promise<PlayerGuardian> {
  return await apiFetch<PlayerGuardian>(`/api/players/${playerId}/guardian`, { method: 'GET', retry: 0 });
}

export async function savePlayerGuardian(playerId: string, payload: SavePlayerGuardianRequest): Promise<PlayerGuardian> {
  return await apiFetch<PlayerGuardian>(`/api/players/${playerId}/guardian`, { method: 'PUT', body: payload, retry: 0 });
}

// Teams and coaches are set up by administrators.
export async function createTeam(payload: SaveTeamRequest & { coachId?: string | null }): Promise<TeamSummary> {
  return await apiFetch<TeamSummary>(`/api/teams`, { method: 'POST', body: payload, retry: 0 });
}

export async function updateTeam(teamId: string, payload: SaveTeamRequest): Promise<TeamSummary> {
  return await apiFetch<TeamSummary>(`/api/teams/${teamId}`, { method: 'PUT', body: payload, retry: 0 });
}

export async function deactivateTeam(teamId: string): Promise<TeamSummary> {
  return await apiFetch<TeamSummary>(`/api/teams/${teamId}/deactivate`, { method: 'POST', retry: 0 });
}

export async function createCoach(payload: SaveCoachRequest): Promise<CoachSummary> {
  return await apiFetch<CoachSummary>(`/api/coaches`, { method: 'POST', body: payload, retry: 0 });
}

export async function updateCoach(coachId: string, payload: SaveCoachRequest): Promise<CoachSummary> {
  return await apiFetch<CoachSummary>(`/api/coaches/${coachId}`, { method: 'PUT', body: payload, retry: 0 });
}

// Makes the coach responsible for the team (replacing any previous coach).
export async function assignCoachTeam(coachId: string, teamId: string): Promise<unknown> {
  return await apiFetch(`/api/coaches/${coachId}/team`, { method: 'POST', body: { teamId }, retry: 0 });
}

// The login uses the coach record's email; the coach signs in with this password.
export async function createCoachLogin(email: string, password: string): Promise<unknown> {
  return await apiFetch(`/api/auth/users`, { method: 'POST', body: { email, password, role: 'Coach' }, retry: 0 });
}

export async function fetchPlayerProfile(playerId: string): Promise<PlayerProfileResponse> {
  return await apiFetch<PlayerProfileResponse>(`/api/players/${playerId}/profile`, {
    method: 'GET',
    retry: 0,
  });
}

export async function fetchMatches(teamId?: string): Promise<MatchSummary[]> {
  const query = teamId ? `?teamId=${teamId}` : '';

  return await apiFetch<MatchSummary[]>(`/api/matches${query}`, {
    method: 'GET',
    retry: 0,
  });
}

export async function createMatch(payload: CreateMatchRequest): Promise<MatchSummary> {
  return await apiFetch<MatchSummary>(`/api/matches`, {
    method: 'POST',
    body: payload,
    retry: 0,
  });
}

export async function updateMatch(matchId: string, payload: CreateMatchRequest): Promise<MatchSummary> {
  return await apiFetch<MatchSummary>(`/api/matches/${matchId}`, {
    method: 'PUT',
    body: payload,
    retry: 0,
  });
}

export async function deleteMatch(matchId: string): Promise<{ message: string }> {
  return await apiFetch<{ message: string }>(`/api/matches/${matchId}`, {
    method: 'DELETE',
    retry: 0,
  });
}
