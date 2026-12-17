<script setup lang="ts">
import {
  fetchAcademy,
  fetchMatches,
  fetchPlayerAttendanceSummary,
  fetchPlayerProfile,
  fetchPlayers,
  fetchTeams,
  fetchTrainingSessions,
} from '~/services/apiService';
import type {
  AttendanceStatisticsSummary,
  DashboardPlayerView,
  MatchSummary,
  PlayerProfileResponse,
  PlayerSummary,
  TrainingSessionSummary,
} from '~/types/api';
import { sectionLabel } from '~/composables/useSection';

// Everything on this page comes from the API. Each panel loads on its own and shows an empty
// state rather than sample content when there is nothing to show yet.
const TABLE_ROWS = 5;
const PANEL_ITEMS = 3;

// The academy may not be set up yet; the dashboard still loads and says so.
const { data: academyData } = await useAsyncData('dashboardAcademy', () => fetchAcademy().catch(() => null));

// The academy's own banner photo, when it has one (see utils/academyContent.ts).
const academyBanner = computed(() => academyContentFor(academyData.value).banner ?? null);
const bannerStyle = computed(() => academyBanner.value
  ? {
      '--banner-image': `url('${academyBanner.value.src}')`,
      '--banner-position': academyBanner.value.position ?? 'center',
      ...academyAccentStyle(academyData.value),
    }
  : {});
const { data: playersData, pending: playersPending, error: playersError } = await useAsyncData<PlayerSummary[]>('dashboardPlayers', () => fetchPlayers());
const { data: teamsData } = await useAsyncData('dashboardTeams', () => fetchTeams().catch(() => []));
const { data: sessionsData, error: sessionsError } = await useAsyncData<TrainingSessionSummary[]>('dashboardSessions', () => fetchTrainingSessions());
const { data: matchesData, error: matchesError } = await useAsyncData<MatchSummary[]>('dashboardMatches', () => fetchMatches());

// The header's section picker narrows every panel to one age group.
const { section, teamIdsIn, inSection } = useSection();
const sectionTeamIds = computed(() => teamIdsIn(teamsData.value));

const activePlayers = computed(() =>
  (playersData.value ?? []).filter(player => player.isActive && inSection(sectionTeamIds.value, player.teamId)));
const activeTeamCount = computed(() =>
  (teamsData.value ?? []).filter(team => team.isActive && inSection(sectionTeamIds.value, team.id)).length);

// Profiles of every active player: status and attendance for the table, and their development
// goals for the goals panel. Attendance summaries only for the table rows, to tell "no sessions
// recorded" apart from 0%. One failed profile does not blank the whole panel.
type PlayerDetails = { player: PlayerSummary; profile: PlayerProfileResponse | null; attendance: AttendanceStatisticsSummary | null };

const { data: detailsData, pending: detailsPending } = await useAsyncData<PlayerDetails[]>(
  'dashboardPlayerDetails',
  () => Promise.all(activePlayers.value.map(async (player, index) => {
    const [profile, attendance] = await Promise.all([
      fetchPlayerProfile(player.id).catch(() => null),
      index < TABLE_ROWS ? fetchPlayerAttendanceSummary(player.id).catch(() => null) : Promise.resolve(null),
    ]);
    return { player, profile, attendance };
  })),
  { watch: [activePlayers] },
);

const todayKey = localDateKey(new Date());

const summaryCards = computed(() => {
  const nextMatch = upcomingMatches.value[0];
  return [
    { label: 'Active players', value: String(activePlayers.value.length), change: playersInTeamsText.value },
    { label: 'Teams', value: String(activeTeamCount.value), change: activeTeamCount.value === 1 ? 'Active team' : 'Active teams' },
    {
      label: 'Academy',
      value: academyData.value?.name ?? 'Not set up',
      change: academyData.value?.location ?? 'The academy this platform manages',
      // Contact number, shown as a tap-to-call link.
      phone: academyData.value?.contactPhone ?? null,
    },
    nextMatch
      ? { label: 'Next fixture', value: formatShortDate(nextMatch.matchDate), change: `${nextMatch.teamName} vs ${nextMatch.opponent}` }
      : { label: 'Next fixture', value: '—', change: 'No upcoming fixtures' },
  ];
});

const playersInTeamsText = computed(() => {
  const withoutTeam = activePlayers.value.filter(player => !player.teamId).length;
  return withoutTeam ? `${withoutTeam} not in a team yet` : 'All assigned to teams';
});

const playerOverview = computed<DashboardPlayerView[]>(() =>
  (detailsData.value ?? []).slice(0, TABLE_ROWS).map(({ player, profile, attendance }) => ({
    id: player.id,
    player: `${player.firstName} ${player.lastName}`,
    age: ageFrom(player.dateOfBirth),
    team: player.teamName || 'No team',
    status: profile?.status ?? '—',
    attendance: !profile
      ? '—'
      : attendance && attendance.totalRecords === 0 ? 'No sessions' : `${profile.attendancePercentage}%`,
  })),
);

// Sessions from today on, soonest first.
const upcomingSessions = computed(() =>
  (sessionsData.value ?? []).filter(session => inSection(sectionTeamIds.value, session.teamId))
    .filter(session => session.sessionDate.slice(0, 10) >= todayKey)
    .sort((a, b) => `${a.sessionDate}${a.startTime}`.localeCompare(`${b.sessionDate}${b.startTime}`))
    .slice(0, PANEL_ITEMS),
);

// Open goals across all active players, nearest deadline first.
const openGoals = computed(() =>
  (detailsData.value ?? [])
    .flatMap(({ player, profile }) => (profile?.developmentGoals ?? []).map(goal => ({
      ...goal,
      owner: `${player.firstName} ${player.lastName}`,
      playerId: player.id,
    })))
    .filter(goal => !['completed', 'achieved', 'cancelled'].includes(goal.status.toLowerCase()))
    .sort((a, b) => a.deadline.localeCompare(b.deadline))
    .slice(0, PANEL_ITEMS),
);

// Fixtures from today on without a result, soonest first.
const upcomingMatches = computed(() =>
  (matchesData.value ?? []).filter(match => inSection(sectionTeamIds.value, match.teamId))
    .filter(match => !match.result && match.matchDate.slice(0, 10) >= todayKey)
    .sort((a, b) => a.matchDate.localeCompare(b.matchDate))
    .slice(0, PANEL_ITEMS),
);

function localDateKey(date: Date) {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

function ageFrom(dateOfBirth?: string | null): number | null {
  if (!dateOfBirth) {
    return null;
  }

  const born = new Date(dateOfBirth);
  if (Number.isNaN(born.getTime())) {
    return null;
  }

  const today = new Date();
  let age = today.getFullYear() - born.getFullYear();
  if (today.getMonth() < born.getMonth() || (today.getMonth() === born.getMonth() && today.getDate() < born.getDate())) {
    age -= 1;
  }
  return age;
}

function formatShortDate(value: string) {
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? value
    : date.toLocaleDateString('en-ZA', { weekday: 'short', day: 'numeric', month: 'short' });
}

function venueLabel(match: MatchSummary) {
  if (match.isHome === true) {
    return 'Home';
  }
  if (match.isHome === false) {
    return 'Away';
  }
  return match.venue || 'Venue not recorded';
}

function goalPercent(current: number, target: number) {
  return target > 0 ? Math.min(100, Math.max(0, Math.round((current / target) * 100))) : 0;
}

const statusClass = (status: string) => status.toLowerCase().replace(/\s+/g, '-');
</script>

<template>
  <div>
    <section class="dashboard-header" :class="{ 'has-banner': academyBanner }" :style="bannerStyle">
      <div>
        <p class="eyebrow">{{ academyData?.name ?? 'Academy dashboard' }}{{ section ? ` · ${sectionLabel(section)}` : '' }}</p>
        <h1>Player development at a glance</h1>
        <p class="summary">
          Track your academy performance, monitor player progression, and keep training priorities aligned with the weekly coaching plan.
        </p>
      </div>

      <NuxtLink to="/players?add=1" class="primary-action">+ Add player</NuxtLink>
    </section>

    <section class="stats-grid">
      <article v-for="item in summaryCards" :key="item.label" class="stat-card">
        <span>{{ item.label }}</span>
        <strong>{{ item.value }}</strong>
        <small>{{ item.change }}</small>
        <a v-if="item.phone" :href="`tel:${item.phone.replace(/[^+\d]/g, '')}`" class="contact-link">
          ☎ {{ item.phone }}
        </a>
      </article>
    </section>

    <section class="content-grid">
      <article class="panel large-panel">
        <div class="panel-header">
          <h2>Player overview</h2>
          <NuxtLink to="/players" class="link-button">View all</NuxtLink>
        </div>

        <p v-if="playersPending" class="empty">Loading players…</p>
        <p v-else-if="playersError" class="empty">Players could not be loaded.</p>
        <p v-else-if="!playerOverview.length && !detailsPending" class="empty">
          {{ section ? `No active players in ${section} yet.` : 'No active players yet.' }} <NuxtLink to="/players?add=1" class="link-button">Add a player</NuxtLink>
        </p>
        <div v-else class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Player</th>
                <th>Age</th>
                <th>Team</th>
                <th>Status</th>
                <th>Attendance</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="player in playerOverview" :key="player.id">
                <td>
                  <NuxtLink :to="`/players/${player.id}`" class="player-link">
                    {{ player.player }}
                  </NuxtLink>
                </td>
                <td>{{ player.age ?? '—' }}</td>
                <td>{{ player.team }}</td>
                <td>
                  <span class="status-pill" :class="statusClass(player.status)">
                    {{ player.status }}
                  </span>
                </td>
                <td :class="{ muted: player.attendance === 'No sessions' }">{{ player.attendance }}</td>
              </tr>
            </tbody>
          </table>
          <p v-if="activePlayers.length > playerOverview.length" class="table-note">
            Showing {{ playerOverview.length }} of {{ activePlayers.length }} active players.
          </p>
        </div>
      </article>

      <article class="panel">
        <div class="panel-header">
          <h2>Upcoming training</h2>
          <NuxtLink to="/training" class="link-button">Schedule</NuxtLink>
        </div>

        <p v-if="sessionsError" class="empty">Training sessions could not be loaded.</p>
        <p v-else-if="!upcomingSessions.length" class="empty">
          No sessions planned from today on. <NuxtLink to="/training" class="link-button">Plan one</NuxtLink>
        </p>
        <ul v-else class="stack-list">
          <li v-for="session in upcomingSessions" :key="session.id">
            <strong>{{ session.focus }}</strong>
            <span>{{ session.teamName }}</span>
            <small>{{ formatShortDate(session.sessionDate) }} · {{ session.startTime.slice(0, 5) }} · {{ session.durationMinutes }} min</small>
          </li>
        </ul>
      </article>
    </section>

    <section class="content-grid lower-grid">
      <article class="panel">
        <div class="panel-header">
          <h2>Development goals</h2>
          <NuxtLink to="/players" class="link-button">Players</NuxtLink>
        </div>

        <p v-if="detailsPending && !openGoals.length" class="empty">Loading goals…</p>
        <p v-else-if="!openGoals.length" class="empty">
          No open development goals. Goals set for players will appear here, nearest deadline first.
        </p>
        <template v-else>
          <NuxtLink v-for="goal in openGoals" :key="goal.id" :to="`/players/${goal.playerId}`" class="goal-item">
            <div class="goal-row">
              <strong>{{ goal.title }}</strong>
              <span>{{ goal.owner }}</span>
            </div>
            <div class="progress-bar">
              <span :style="{ width: `${goalPercent(goal.currentValue, goal.targetValue)}%` }" />
            </div>
            <div class="goal-meta">
              <span>{{ goal.currentValue }}/{{ goal.targetValue }}</span>
              <small>Due {{ formatShortDate(goal.deadline) }}</small>
            </div>
          </NuxtLink>
        </template>
      </article>

      <article class="panel">
        <div class="panel-header">
          <h2>Upcoming fixtures</h2>
          <NuxtLink to="/matches" class="link-button">All matches</NuxtLink>
        </div>

        <p v-if="matchesError" class="empty">Fixtures could not be loaded.</p>
        <p v-else-if="!upcomingMatches.length" class="empty">
          No upcoming fixtures. <NuxtLink to="/matches" class="link-button">Add a fixture</NuxtLink>
        </p>
        <ul v-else class="fixture-list">
          <li v-for="match in upcomingMatches" :key="match.id">
            <div>
              <strong>{{ match.opponent }}</strong>
              <small>{{ match.teamName }} · {{ venueLabel(match) }}</small>
            </div>
            <span>{{ formatShortDate(match.matchDate) }}</span>
          </li>
        </ul>
      </article>
    </section>
  </div>
</template>

<style scoped>
.dashboard-header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 1.5rem;
  margin-bottom: 2rem;
}

/* An academy with a banner photo: the photo sits behind the title, darkened on the left for the
   text, framed in the academy's colour. */
.dashboard-header.has-banner {
  align-items: flex-end;
  min-height: 300px;
  padding: 1.75rem;
  border: 1px solid rgba(var(--academy-rgb), 0.45);
  border-radius: 1rem;
  background:
    linear-gradient(90deg, rgba(2, 8, 23, 0.94) 0%, rgba(2, 8, 23, 0.75) 45%, rgba(2, 8, 23, 0.2) 100%),
    var(--banner-image) var(--banner-position) / cover no-repeat;
}

.dashboard-header.has-banner .summary {
  max-width: 36rem;
}

@media (max-width: 720px) {
  .dashboard-header.has-banner {
    flex-direction: column;
    align-items: flex-start;
    background:
      linear-gradient(rgba(2, 8, 23, 0.8), rgba(2, 8, 23, 0.9)),
      var(--banner-image) var(--banner-position) / cover no-repeat;
  }
}

.eyebrow {
  margin: 0 0 0.75rem;
  color: var(--brand-light);
  font-size: 0.8rem;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
}

h1 {
  margin: 0;
  font-size: clamp(2.2rem, 5vw, 3.2rem);
  color: #f8fafc;
}

.summary {
  max-width: 62ch;
  margin-top: 0.9rem;
  color: #cbd5e1;
  line-height: 1.7;
}

.primary-action,
.link-button {
  border: 0;
  border-radius: 0.8rem;
  cursor: pointer;
  font: inherit;
}

.player-link {
  color: #f8fafc;
  font-weight: 700;
  text-decoration: none;
}

.primary-action {
  box-sizing: border-box;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: 0.9rem 1.25rem;
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
  font-weight: 700;
  text-decoration: none;
  white-space: nowrap;
}

.link-button {
  text-decoration: none;
}

.empty {
  margin: 0;
  color: #94a3b8;
  line-height: 1.6;
}

.muted {
  color: #94a3b8;
}

.table-note {
  margin: 0.75rem 0 0;
  color: #94a3b8;
  font-size: 0.85rem;
}

a.goal-item {
  padding: 0.6rem;
  margin: 0 -0.6rem 0.4rem;
  border-radius: 0.8rem;
  color: inherit;
  text-decoration: none;
}

a.goal-item:hover {
  background: rgba(148, 163, 184, 0.06);
}

.link-button {
  background: transparent;
  color: var(--brand-light);
  font-weight: 600;
}

.stats-grid,
.content-grid {
  display: grid;
  gap: 1.25rem;
}

.stats-grid {
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  margin-bottom: 1.5rem;
}

.stat-card,
.panel {
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1.1rem;
  background: rgba(15, 23, 42, 0.72);
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.02);
}

.stat-card {
  padding: 1.1rem 1.2rem;
}

.stat-card span,
.stat-card small {
  display: block;
  color: #94a3b8;
}

.contact-link {
  display: inline-block;
  margin-top: 0.5rem;
  color: var(--brand-light);
  font-weight: 600;
  text-decoration: none;
}

.contact-link:hover {
  text-decoration: underline;
}

.stat-card strong {
  display: block;
  margin: 0.5rem 0;
  color: #f8fafc;
  font-size: 2rem;
}

.content-grid {
  grid-template-columns: 2fr 1fr;
  margin-bottom: 1.5rem;
}

.lower-grid {
  grid-template-columns: 1.15fr 0.85fr;
}

.panel {
  padding: 1.25rem;
}

.panel-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  margin-bottom: 1rem;
}

.panel-header h2 {
  margin: 0;
  color: #f8fafc;
  font-size: 1.15rem;
}

.table-wrap {
  overflow-x: auto;
}

table {
  width: 100%;
  border-collapse: collapse;
}

th,
td {
  padding: 0.85rem 0.75rem;
  border-bottom: 1px solid rgba(148, 163, 184, 0.18);
  text-align: left;
}

th {
  color: #94a3b8;
  font-size: 0.78rem;
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
}

td {
  color: #e2e8f0;
}

.status-pill {
  display: inline-flex;
  align-items: center;
  padding: 0.3rem 0.6rem;
  border-radius: 9999px;
  font-size: 0.72rem;
  font-weight: 700;
}

.status-pill.on-track {
  background: rgba(var(--ok-rgb), 0.15);
  color: var(--ok-light);
}

.status-pill.improving {
  background: rgba(59, 130, 246, 0.15);
  color: #93c5fd;
}

.status-pill.focus-area {
  background: rgba(251, 191, 36, 0.15);
  color: #fcd34d;
}

.stack-list,
.fixture-list {
  list-style: none;
  padding: 0;
  margin: 0;
  display: grid;
  gap: 0.9rem;
}

.stack-list li,
.fixture-list li {
  display: flex;
  flex-direction: column;
  gap: 0.2rem;
  padding: 0.9rem 0.8rem;
  border: 1px solid rgba(148, 163, 184, 0.15);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.52);
}

.stack-list strong,
.fixture-list strong {
  color: #f8fafc;
}

.stack-list span,
.stack-list small,
.fixture-list small,
.fixture-list span {
  color: #cbd5e1;
}

.goal-item {
  display: grid;
  gap: 0.6rem;
  margin-bottom: 1rem;
}

.goal-item:last-child {
  margin-bottom: 0;
}

.goal-row,
.goal-meta {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
}

.goal-row strong,
.goal-meta span {
  color: #f8fafc;
}

.goal-row span,
.goal-meta small {
  color: #cbd5e1;
}

.progress-bar {
  width: 100%;
  height: 0.6rem;
  border-radius: 9999px;
  background: rgba(148, 163, 184, 0.15);
  overflow: hidden;
}

.progress-bar span {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: linear-gradient(90deg, var(--brand-strong), var(--brand));
}

.fixture-list li {
  flex-direction: row;
  justify-content: space-between;
  align-items: center;
}

@media (max-width: 860px) {
  .dashboard-header,
  .content-grid,
  .lower-grid {
    grid-template-columns: 1fr;
    display: grid;
  }

  .dashboard-header {
    gap: 1rem;
  }

  .primary-action {
    width: 100%;
  }
}
</style>
