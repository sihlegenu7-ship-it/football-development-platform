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

export interface PlayerSummary {
  id: string;
  firstName: string;
  lastName: string;
  preferredFoot?: string | null;
  dateOfBirth?: string | null;
  academyName?: string | null;
  teamName?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface DashboardPlayerView {
  id: string;
  player: string;
  age: number;
  position: string;
  status: string;
  attendance: string;
}
