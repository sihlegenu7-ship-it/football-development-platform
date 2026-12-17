export interface ApiHealthResponse {
  status?: string;
  service?: string;
  environment?: string;
}

export type AttendanceStatus = 'Present' | 'Absent' | 'Excused';

export interface TrainingSessionSummary {
  id: string;
  teamId: string;
  teamName: string;
  coachId?: string;
  coachName?: string;
  sessionDate: string;
  startTime: string;
  durationMinutes: number;
  focus: string;
  notes?: string;
  attendanceRate: number;
  totalPlayers: number;
}

export interface TrainingAttendanceRow {
  id: string;
  playerId: string;
  playerName: string;
  status: AttendanceStatus;
  notes?: string;
}

export interface UpdateTrainingSessionRequest {
  coachId?: string | null;
  sessionDate: string;
  startTime: string;
  durationMinutes: number;
  focus: string;
  notes?: string | null;
}

export interface CreateTrainingSessionRequest extends UpdateTrainingSessionRequest {
  teamId: string;
}

export interface RecordTrainingAttendanceRequest {
  sessionId: string;
  playerId: string;
  status: AttendanceStatus;
  notes?: string | null;
}

export interface TrainingAttendanceRecord {
  id: string;
  sessionId: string;
  playerId: string;
  status: AttendanceStatus;
  notes?: string | null;
  recordedAt: string;
}

export interface ApiValidationError {
  message?: string;
  errors?: Record<string, string[]>;
}

export interface AttendanceStatisticsSummary {
  playerId?: string;
  teamId?: string;
  playerName?: string;
  teamName?: string;
  totalSessions: number;
  totalRecords: number;
  presentCount: number;
  absentCount: number;
  excusedCount: number;
  attendancePercentage: number;
}

export interface ApiOverviewResponse {
  academyCount: number;
  teamCount: number;
  playerCount: number;
  coachCount: number;
  generatedAt: string;
}

export interface AuthUser {
  id: string;
  email: string;
  username?: string;
  roles: string[];
}

// The API's login response. Only the Nuxt server sees it.
export interface AuthLoginResponse {
  token: string;
  expiresAt: string;
  user: AuthUser;
}

// What the site's own login route returns to the browser: no token.
export interface SessionLoginResponse {
  expiresAt: string;
  user: AuthUser;
}

export interface PlayerSummary {
  id: string;
  firstName: string;
  lastName: string;
  preferredFoot?: string | null;
  position?: string | null;
  dateOfBirth?: string | null;
  academyName?: string | null;
  teamId?: string | null;
  teamName?: string | null;
  isActive: boolean;
  createdAt: string;
  // Whether a parent or guardian's permission is recorded. Their contact details are separate.
  consentGiven?: boolean;
}

// POST /api/players. The API places every player in this platform's academy.
export interface CreatePlayerRequest {
  firstName: string;
  lastName: string;
  preferredFoot?: 'Left' | 'Right' | 'Both' | null;
  position?: PlayerPosition | null;
  dateOfBirth?: string | null; // yyyy-mm-dd
  teamId?: string | null;
}

export type PlayerPosition = 'Goalkeeper' | 'Defender' | 'Midfielder' | 'Forward';

// GET /api/players/{id}/match-stats
export interface PlayerMatchStatRecord {
  matchId: string;
  opponent: string;
  matchDate: string;
  isHome?: boolean | null;
  competition?: string | null;
  result?: string | null;
  goals: number;
  assists: number;
  cleanSheet: boolean;
  canEdit: boolean;
}

export interface PlayerMatchStats {
  playerId: string;
  position?: string | null;
  isGoalkeeper: boolean;
  canEdit: boolean;
  totals: { matches: number; goals: number; assists: number; cleanSheets: number };
  records: PlayerMatchStatRecord[];
  availableMatches: { matchId: string; opponent: string; matchDate: string; isHome?: boolean | null; result?: string | null }[];
}

// PUT /api/players/{id}/match-stats/{matchId}
export interface SavePlayerMatchStatsRequest {
  goals: number;
  assists: number;
  cleanSheet: boolean;
}

// PUT /api/players/{id}
export type UpdatePlayerRequest = Omit<CreatePlayerRequest, 'teamId'>;

export interface TeamSummary {
  id: string;
  name: string;
  ageGroup: string;
  academyId: string;
  academyName: string;
  coachId?: string | null;
  coachName?: string | null;
  isActive: boolean;
  createdAt: string;
  playerCount: number;
  // Whether the signed-in user may change this team's records (admin, or its own coach).
  canManage?: boolean;
}

export interface CoachSummary {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  phone?: string | null;
  academyId: string;
  academyName: string;
  teamIds: string[];
  teamNames: string[];
  hasLogin?: boolean;
}

// Parent or guardian contact and permission (POPIA consent). Only administrators and the
// player's own coach can read or change it.
export interface PlayerGuardian {
  playerId: string;
  guardianName?: string | null;
  guardianRelationship?: string | null;
  guardianPhone?: string | null;
  guardianEmail?: string | null;
  consentGiven: boolean;
  consentDate?: string | null;
}

export type SavePlayerGuardianRequest = Omit<PlayerGuardian, 'playerId'>;

export interface SaveAcademyRequest {
  name: string;
  description?: string | null;
  location?: string | null;
  contactEmail?: string | null;
  contactPhone?: string | null;
  logoUrl?: string | null;
  brandColour?: string | null;
}

export interface SaveTeamRequest {
  name: string;
  ageGroup: string;
}

export interface SaveCoachRequest {
  firstName: string;
  lastName: string;
  email: string;
  phone?: string | null;
}

export interface PlayerProfileAssessment {
  id: string;
  assessmentDate: string;
  category: string;
  area: string;
  score: number;
  notes?: string | null;
  coachName?: string | null;
}

export interface PlayerProfileGoal {
  id: string;
  title: string;
  description?: string | null;
  category: string;
  currentValue: number;
  targetValue: number;
  deadline: string;
  status: string;
  coachNotes?: string | null;
  coachName?: string | null;
  progress: number;
}

export interface PlayerProfileDevelopmentHistoryItem {
  label: string;
  value: number;
}

export interface PlayerProfileMatch {
  id: string;
  opponent: string;
  result: string;
  competition: string;
  matchDate: string;
  starts: boolean;
  minutesPlayed: number;
  goals: number;
  assists: number;
}

export interface AcademySummary {
  id: string;
  name: string;
  description?: string | null;
  location?: string | null;
  contactEmail?: string | null;
  contactPhone?: string | null;
  // Optional branding, shown only in this academy's own areas.
  logoUrl?: string | null;
  brandColour?: string | null;
  isActive: boolean;
  teamCount: number;
  coachCount: number;
  playerCount: number;
}

export interface MatchSummary {
  id: string;
  teamId: string;
  teamName: string;
  // An external club entered by name; it has no account or team on this platform.
  opponent: string;
  // Null for fixtures recorded before home/away was tracked.
  isHome?: boolean | null;
  matchDate: string;
  competition: string;
  venue?: string | null;
  result?: string | null;
  notes?: string | null;
  createdAt?: string | null;
}

export interface CreateMatchRequest {
  teamId: string;
  opponent: string;
  isHome?: boolean | null;
  matchDate: string;
  competition: string;
  venue?: string | null;
  result?: string | null;
  notes?: string | null;
}

export interface PlayerProfileResponse {
  id: string;
  name: string;
  teamName: string;
  preferredFoot?: string | null;
  dateOfBirth?: string | null;
  age: number;
  position: string;
  joinDate: string;
  attendancePercentage: number;
  status: string;
  progress: number;
  developmentSummary: string;
  recentAssessment: string;
  assessments: PlayerProfileAssessment[];
  developmentHistory: PlayerProfileDevelopmentHistoryItem[];
  developmentGoals: PlayerProfileGoal[];
  recentMatches: PlayerProfileMatch[];
}

export interface DashboardPlayerView {
  id: string;
  player: string;
  age: number | null;
  team: string;
  status: string;
  attendance: string;
}
