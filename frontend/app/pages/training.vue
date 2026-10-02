<script setup lang="ts">
const attendanceSummary = [
  { label: 'Sessions this week', value: '4', note: 'Across 3 teams' },
  { label: 'Average attendance', value: '91%', note: '+4% vs last week' },
  { label: 'Players present', value: '28', note: 'Out of 32' },
  { label: 'Excused absences', value: '3', note: 'Awaiting review' },
];

const upcomingSessions = [
  {
    title: 'Technical passing patterns',
    team: 'U15 Blue',
    day: 'Monday',
    time: '17:30',
    focus: 'Passing under pressure',
    coach: 'Coach Lewis',
  },
  {
    title: 'Transition play',
    team: 'U17 Gold',
    day: 'Tuesday',
    time: '18:00',
    focus: 'Pressing and counter attack',
    coach: 'Coach Mpho',
  },
  {
    title: 'Decision-making drill',
    team: 'U13 Red',
    day: 'Wednesday',
    time: '17:00',
    focus: 'When to play forward',
    coach: 'Coach Ramos',
  },
  {
    title: 'Finishing practice',
    team: 'U15 Gold',
    day: 'Thursday',
    time: '18:30',
    focus: 'Composed finishing',
    coach: 'Coach Moyo',
  },
];

const attendanceRows = [
  { player: 'Liam Smith', team: 'U15 Blue', status: 'Present', note: 'Excellent passing rhythm' },
  { player: 'Joshua Nkosi', team: 'U15 Gold', status: 'Present', note: 'High pressing intensity' },
  { player: 'Aiden Morel', team: 'U17 Gold', status: 'Absent', note: 'School commitment' },
  { player: 'Mpho Dlamini', team: 'U13 Red', status: 'Excused', note: 'Medical appointment' },
  { player: 'Daniel Sibanda', team: 'U15 Blue', status: 'Present', note: 'Strong carry-through play' },
  { player: 'Thabo Mokoena', team: 'U13 Red', status: 'Present', note: 'Good midfield scanning' },
];

const statusClass = (status: string) => status.toLowerCase().replace(/\s+/g, '-');
</script>

<template>
  <section class="page-header">
    <div>
      <p class="eyebrow">Training and attendance</p>
      <h1>Weekly coaching overview</h1>
    </div>
    <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
  </section>

  <section class="stats-grid">
    <article v-for="item in attendanceSummary" :key="item.label" class="stat-card">
      <span>{{ item.label }}</span>
      <strong>{{ item.value }}</strong>
      <small>{{ item.note }}</small>
    </article>
  </section>

  <section class="content-grid">
    <article class="panel">
      <div class="panel-header">
        <h2>Upcoming training sessions</h2>
        <button type="button" class="link-button">Schedule</button>
      </div>

      <div class="session-list">
        <div v-for="session in upcomingSessions" :key="session.title" class="session-card">
          <div class="session-head">
            <div>
              <strong>{{ session.title }}</strong>
              <span>{{ session.team }}</span>
            </div>
            <span class="chip">{{ session.day }}</span>
          </div>
          <div class="session-meta">
            <span>{{ session.time }}</span>
            <span>{{ session.coach }}</span>
          </div>
          <p>{{ session.focus }}</p>
        </div>
      </div>
    </article>

    <article class="panel">
      <div class="panel-header">
        <h2>Attendance snapshot</h2>
        <button type="button" class="link-button">Export</button>
      </div>

      <div class="summary-metric">
        <strong>91%</strong>
        <span>Attendance rate</span>
      </div>

      <ul class="legend-list">
        <li><span class="dot present" /> Present</li>
        <li><span class="dot absent" /> Absent</li>
        <li><span class="dot excused" /> Excused</li>
      </ul>
    </article>
  </section>

  <section class="panel table-panel">
    <div class="panel-header">
      <h2>Latest attendance</h2>
      <button type="button" class="link-button">Review all</button>
    </div>

    <div class="table-wrap">
      <table>
        <thead>
          <tr>
            <th>Player</th>
            <th>Team</th>
            <th>Status</th>
            <th>Notes</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in attendanceRows" :key="row.player">
            <td>{{ row.player }}</td>
            <td>{{ row.team }}</td>
            <td>
              <span class="status-pill" :class="statusClass(row.status)">{{ row.status }}</span>
            </td>
            <td>{{ row.note }}</td>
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
  grid-template-columns: 1.5fr 0.75fr;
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

.session-list {
  display: grid;
  gap: 0.9rem;
}

.session-card {
  display: grid;
  gap: 0.55rem;
  padding: 1rem;
  border: 1px solid rgba(148, 163, 184, 0.18);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.5);
}

.session-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
}

.session-head strong,
.session-head span,
.session-meta,
.session-card p {
  color: #e2e8f0;
}

.session-head span,
.session-meta,
.session-card p {
  font-size: 0.9rem;
}

.session-head strong {
  display: block;
  margin-bottom: 0.2rem;
}

.session-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  color: #cbd5e1;
}

.chip {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: 0.35rem 0.6rem;
  border-radius: 9999px;
  background: rgba(34, 197, 94, 0.12);
  color: #86efac;
  font-size: 0.7rem;
  font-weight: 700;
}

.summary-metric {
  display: grid;
  gap: 0.2rem;
  padding: 0.75rem 0 1rem;
}

.summary-metric strong {
  font-size: 2.1rem;
  color: #f8fafc;
}

.summary-metric span,
.legend-list {
  color: #cbd5e1;
}

.legend-list {
  list-style: none;
  display: grid;
  gap: 0.75rem;
  padding: 0;
  margin: 0;
}

.legend-list li {
  display: flex;
  align-items: center;
  gap: 0.6rem;
}

.dot {
  width: 0.7rem;
  height: 0.7rem;
  border-radius: 50%;
  display: inline-block;
}

.dot.present { background: #22c55e; }
.dot.absent { background: #f87171; }
.dot.excused { background: #fbbf24; }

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

.status-pill {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: 0.35rem 0.7rem;
  border-radius: 9999px;
  font-size: 0.7rem;
  font-weight: 700;
}

.status-pill.present {
  background: rgba(34, 197, 94, 0.14);
  color: #86efac;
}

.status-pill.absent {
  background: rgba(248, 113, 113, 0.12);
  color: #fca5a5;
}

.status-pill.excused {
  background: rgba(251, 191, 36, 0.14);
  color: #fcd34d;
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
