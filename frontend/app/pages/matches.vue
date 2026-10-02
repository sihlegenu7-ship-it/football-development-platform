<script setup lang="ts">
const summaryCards = [
  { label: 'Matches this month', value: '12', note: 'Across 4 teams' },
  { label: 'Wins', value: '7', note: '58% win rate' },
  { label: 'Goals scored', value: '31', note: '+8 vs last month' },
  { label: 'Avg. possession', value: '61%', note: 'Team shape improvement' },
];

const upcomingFixtures = [
  {
    team: 'U15 Blue',
    opponent: 'Atlantic FC',
    date: 'Fri 18 Oct',
    venue: 'Home',
    competition: 'League',
    status: 'Confirmed',
  },
  {
    team: 'U17 Gold',
    opponent: 'Harbour City',
    date: 'Tue 22 Oct',
    venue: 'Away',
    competition: 'Cup',
    status: 'Travel booked',
  },
  {
    team: 'U13 Red',
    opponent: 'City Rangers',
    date: 'Sat 26 Oct',
    venue: 'Home',
    competition: 'League',
    status: 'Confirmed',
  },
  {
    team: 'U15 Gold',
    opponent: 'Westfield Academy',
    date: 'Wed 30 Oct',
    venue: 'Away',
    competition: 'Development',
    status: 'Pending',
  },
];

const playerStats = [
  { player: 'Liam Smith', team: 'U15 Blue', minutes: '360', goals: 5, assists: 3, rating: 8.4 },
  { player: 'Joshua Nkosi', team: 'U15 Gold', minutes: '315', goals: 4, assists: 4, rating: 8.1 },
  { player: 'Aiden Morel', team: 'U17 Gold', minutes: '402', goals: 2, assists: 1, rating: 7.6 },
  { player: 'Mpho Dlamini', team: 'U13 Red', minutes: '330', goals: 6, assists: 2, rating: 8.7 },
];

const recentResults = [
  { team: 'U15 Blue', opponent: 'City Rangers', result: '3-1 win', score: '3-1', note: 'High pressing intensity' },
  { team: 'U17 Gold', opponent: 'Harbour City', result: '2-2 draw', score: '2-2', note: 'Late equaliser' },
  { team: 'U13 Red', opponent: 'Northside FC', result: '1-0 win', score: '1-0', note: 'Compact defensive block' },
];

const statusClass = (status: string) => status.toLowerCase().replace(/\s+/g, '-');
</script>

<template>
  <section class="page-header">
    <div>
      <p class="eyebrow">Match management</p>
      <h1>Match overview</h1>
    </div>
    <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
  </section>

  <section class="stats-grid">
    <article v-for="item in summaryCards" :key="item.label" class="stat-card">
      <span>{{ item.label }}</span>
      <strong>{{ item.value }}</strong>
      <small>{{ item.note }}</small>
    </article>
  </section>

  <section class="content-grid">
    <article class="panel">
      <div class="panel-header">
        <h2>Upcoming fixtures</h2>
        <button type="button" class="link-button">Add match</button>
      </div>

      <div class="fixture-list">
        <div v-for="fixture in upcomingFixtures" :key="`${fixture.team}-${fixture.date}`" class="fixture-card">
          <div class="fixture-head">
            <div>
              <strong>{{ fixture.team }}</strong>
              <span>{{ fixture.opponent }}</span>
            </div>
            <span class="chip" :class="statusClass(fixture.status)">{{ fixture.status }}</span>
          </div>

          <div class="fixture-meta">
            <span>{{ fixture.date }}</span>
            <span>{{ fixture.venue }}</span>
            <span>{{ fixture.competition }}</span>
          </div>
        </div>
      </div>
    </article>

    <article class="panel">
      <div class="panel-header">
        <h2>Recent results</h2>
        <button type="button" class="link-button">Review</button>
      </div>

      <ul class="result-list">
        <li v-for="result in recentResults" :key="`${result.team}-${result.result}`">
          <div>
            <strong>{{ result.team }}</strong>
            <small>{{ result.opponent }}</small>
          </div>
          <div class="result-score">
            <span>{{ result.score }}</span>
            <small>{{ result.note }}</small>
          </div>
        </li>
      </ul>
    </article>
  </section>

  <section class="panel table-panel">
    <div class="panel-header">
      <h2>Player match statistics</h2>
      <button type="button" class="link-button">Export</button>
    </div>

    <div class="table-wrap">
      <table>
        <thead>
          <tr>
            <th>Player</th>
            <th>Team</th>
            <th>Minutes</th>
            <th>Goals</th>
            <th>Assists</th>
            <th>Rating</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="entry in playerStats" :key="entry.player">
            <td>{{ entry.player }}</td>
            <td>{{ entry.team }}</td>
            <td>{{ entry.minutes }}</td>
            <td>{{ entry.goals }}</td>
            <td>{{ entry.assists }}</td>
            <td>{{ entry.rating }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>

<style scoped>
.page-header {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 1rem;
  margin-bottom: 1.5rem;
}

.eyebrow {
  margin: 0 0 0.65rem;
  color: #86efac;
  font-size: 0.8rem;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
}

h1 {
  margin: 0;
  color: #f8fafc;
  font-size: clamp(2.1rem, 5vw, 3rem);
}

.secondary-action,
.link-button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border: 0;
  border-radius: 0.8rem;
  font-weight: 700;
  text-decoration: none;
  cursor: pointer;
}

.secondary-action {
  padding: 0.8rem 1rem;
  background: rgba(148, 163, 184, 0.08);
  color: #e2e8f0;
}

.link-button {
  background: transparent;
  color: #86efac;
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
  grid-template-columns: 1.3fr 0.9fr;
  margin-bottom: 1.5rem;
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
}

.fixture-list,
.result-list {
  display: grid;
  gap: 0.85rem;
}

.fixture-card,
.result-list li {
  padding: 1rem;
  border: 1px solid rgba(148, 163, 184, 0.18);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.5);
}

.fixture-head,
.result-list li {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
}

.fixture-head strong,
.result-score span,
.result-list strong {
  color: #f8fafc;
}

.fixture-head span,
.fixture-meta,
.result-list small,
.result-score small {
  color: #cbd5e1;
}

.fixture-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-top: 0.8rem;
  font-size: 0.9rem;
}

.result-score {
  text-align: right;
}

.result-score span {
  display: block;
  font-size: 1.1rem;
  font-weight: 700;
}

.chip {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: 0.35rem 0.7rem;
  border-radius: 9999px;
  font-size: 0.7rem;
  font-weight: 700;
}

.chip.confirmed {
  background: rgba(34, 197, 94, 0.14);
  color: #86efac;
}

.chip.travel-booked,
.chip.pending {
  background: rgba(59, 130, 246, 0.12);
  color: #93c5fd;
}

.table-panel {
  overflow: hidden;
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
  padding: 0.9rem 0.75rem;
  border-bottom: 1px solid rgba(148, 163, 184, 0.14);
  text-align: left;
  vertical-align: middle;
  color: #e2e8f0;
}

th {
  color: #94a3b8;
  font-size: 0.75rem;
  letter-spacing: 0.08em;
  text-transform: uppercase;
}

@media (max-width: 760px) {
  .page-header,
  .content-grid {
    display: grid;
    grid-template-columns: 1fr;
  }

  .secondary-action {
    width: 100%;
  }
}
</style>
