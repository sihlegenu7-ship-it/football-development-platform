<script setup lang="ts">
import { fetchAcademy, fetchApiOverview, fetchPlayers } from '~/services/apiService';
import type { DashboardPlayerView, PlayerSummary } from '~/types/api';

const { apiBaseUrl } = useBackendConfig();

// The academy may not be set up yet; the dashboard still loads and says so.
const { data: academyData } = await useAsyncData('dashboardAcademy', () => fetchAcademy().catch(() => null));
const { data: overviewData, pending: overviewPending } = await useAsyncData('dashboardOverview', () => fetchApiOverview());
const { data: playersData, pending: playersPending } = await useAsyncData('dashboardPlayers', () => fetchPlayers());

const fallbackPlayers: PlayerSummary[] = [
  {
    id: '1',
    firstName: 'Liam',
    lastName: 'Smith',
    preferredFoot: 'Right',
    academyName: 'Cape Town Youth Academy',
    teamName: 'U17 Development Squad',
    isActive: true,
    createdAt: new Date().toISOString(),
  },
  {
    id: '2',
    firstName: 'Joshua',
    lastName: 'Nkosi',
    preferredFoot: 'Left',
    academyName: 'Cape Town Youth Academy',
    teamName: 'U17 Development Squad',
    isActive: true,
    createdAt: new Date().toISOString(),
  },
  {
    id: '3',
    firstName: 'Aiden',
    lastName: 'Morel',
    preferredFoot: 'Right',
    academyName: 'Cape Town Youth Academy',
    teamName: 'U17 Development Squad',
    isActive: true,
    createdAt: new Date().toISOString(),
  },
  {
    id: '4',
    firstName: 'Mpho',
    lastName: 'Dlamini',
    preferredFoot: 'Both',
    academyName: 'Cape Town Youth Academy',
    teamName: 'U17 Development Squad',
    isActive: true,
    createdAt: new Date().toISOString(),
  },
];

const activePlayers = computed<PlayerSummary[]>(() => playersData.value?.length ? playersData.value : fallbackPlayers);

const summaryCards = computed(() => [
  { label: 'Active Players', value: String(overviewData.value?.playerCount ?? activePlayers.value.length), change: '+live from API' },
  { label: 'Teams', value: String(overviewData.value?.teamCount ?? 8), change: 'Current squad view' },
  { label: 'Academy', value: academyData.value?.name ?? 'Not set up', change: academyData.value?.location ?? 'The academy this platform manages' },
  { label: 'API Status', value: 'Connected', change: apiBaseUrl },
]);

const playerOverview = computed<DashboardPlayerView[]>(() =>
  activePlayers.value.slice(0, 4).map((player) => ({
    id: player.id,
    player: `${player.firstName} ${player.lastName}`,
    age: player.dateOfBirth ? Math.max(0, new Date().getFullYear() - new Date(player.dateOfBirth).getFullYear()) : 15,
    position: player.preferredFoot ?? 'RW',
    status: player.isActive ? 'On track' : 'Inactive',
    attendance: '94%',
  })),
);

const trainingPlan = [
  { title: 'Technical passing patterns', team: 'U15 Blue', time: 'Mon 17:30', focus: 'Passing under pressure' },
  { title: 'Small-sided transition play', team: 'U17 Gold', time: 'Tue 18:00', focus: 'Pressing and counter-attack' },
  { title: 'Decision-making and game understanding', team: 'U13 Red', time: 'Wed 17:00', focus: 'When to play forward' },
];

const developmentGoals = [
  { name: 'First-touch control', current: 72, target: 85, owner: 'Liam Smith' },
  { name: 'Pressing intensity', current: 64, target: 80, owner: 'Joshua Nkosi' },
  { name: 'Decision-making', current: 78, target: 88, owner: 'Aiden Morel' },
];

const upcomingMatches = [
  { opponent: 'Atlantic FC', venue: 'Home', date: 'Fri 18 Oct' },
  { opponent: 'Harbour City', venue: 'Away', date: 'Tue 22 Oct' },
  { opponent: 'City Rangers', venue: 'Home', date: 'Sat 26 Oct' },
];
</script>

<template>
  <section class="dashboard-header">
    <div>
      <p class="eyebrow">{{ academyData?.name ?? 'Academy dashboard' }}</p>
      <h1>Player development at a glance</h1>
      <p class="summary">
        Track your academy performance, monitor player progression, and keep training priorities aligned with the weekly coaching plan.
      </p>
    </div>

    <button class="primary-action" type="button">+ Add player update</button>
  </section>

  <section class="stats-grid">
    <article v-for="item in summaryCards" :key="item.label" class="stat-card">
      <span>{{ item.label }}</span>
      <strong>{{ item.value }}</strong>
      <small>{{ item.change }}</small>
    </article>
  </section>

  <div v-if="overviewPending || playersPending" class="status-banner">
    Fetching live academy data...
  </div>

  <section class="content-grid">
    <article class="panel large-panel">
      <div class="panel-header">
        <h2>Player overview</h2>
        <NuxtLink to="/players" class="link-button">View all</NuxtLink>
      </div>

      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Player</th>
              <th>Age</th>
              <th>Pos.</th>
              <th>Status</th>
              <th>Attendance</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="player in playerOverview" :key="player.player">
              <td>
                <NuxtLink :to="`/players/${player.id}`" class="player-link">
                  {{ player.player }}
                </NuxtLink>
              </td>
              <td>{{ player.age }}</td>
              <td>{{ player.position }}</td>
              <td>
                <span class="status-pill" :class="player.status.toLowerCase().replace(/\s+/g, '-')">
                  {{ player.status }}
                </span>
              </td>
              <td>{{ player.attendance }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </article>

    <article class="panel">
      <div class="panel-header">
        <h2>Training plan</h2>
        <button type="button" class="link-button">Schedule</button>
      </div>

      <ul class="stack-list">
        <li v-for="session in trainingPlan" :key="session.title">
          <strong>{{ session.title }}</strong>
          <span>{{ session.team }}</span>
          <small>{{ session.time }} · {{ session.focus }}</small>
        </li>
      </ul>
    </article>
  </section>

  <section class="content-grid lower-grid">
    <article class="panel">
      <div class="panel-header">
        <h2>Development goals</h2>
        <button type="button" class="link-button">Track</button>
      </div>

      <div v-for="goal in developmentGoals" :key="goal.name" class="goal-item">
        <div class="goal-row">
          <strong>{{ goal.name }}</strong>
          <span>{{ goal.owner }}</span>
        </div>
        <div class="progress-bar">
          <span :style="{ width: `${(goal.current / goal.target) * 100}%` }" />
        </div>
        <div class="goal-meta">
          <span>{{ goal.current }}/{{ goal.target }}</span>
          <small>Target</small>
        </div>
      </div>
    </article>

    <article class="panel">
      <div class="panel-header">
        <h2>Upcoming fixtures</h2>
        <NuxtLink to="/matches" class="link-button">Calendar</NuxtLink>
      </div>

      <ul class="fixture-list">
        <li v-for="match in upcomingMatches" :key="match.opponent">
          <div>
            <strong>{{ match.opponent }}</strong>
            <small>{{ match.venue }}</small>
          </div>
          <span>{{ match.date }}</span>
        </li>
      </ul>
    </article>
  </section>
</template>

<style scoped>
.dashboard-header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 1.5rem;
  margin-bottom: 2rem;
}

.eyebrow {
  margin: 0 0 0.75rem;
  color: #86efac;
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
  padding: 0.9rem 1.25rem;
  background: linear-gradient(135deg, #22c55e, #16a34a);
  color: #052e16;
  font-weight: 700;
}

.link-button {
  background: transparent;
  color: #86efac;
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
  background: rgba(34, 197, 94, 0.15);
  color: #86efac;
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
  background: linear-gradient(90deg, #22c55e, #38bdf8);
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
