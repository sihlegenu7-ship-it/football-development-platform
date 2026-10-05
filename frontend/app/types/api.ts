export interface ApiHealthResponse {
  status?: string;
  service?: string;
  environment?: string;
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
