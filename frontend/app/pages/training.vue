<script setup lang="ts">
import { fetchTrainingSessions } from '~/services/apiService';

const { data: sessions, pending, error } = await useAsyncData('training-sessions', () => fetchTrainingSessions());

const attendanceSummary = computed(() => {
  if (!sessions.value || sessions.value.length === 0) {
    return [
      { label: 'Sessions this week', value: '0', note: 'No sessions yet' },
      { label: 'Average attendance', value: '0%', note: 'Waiting for data' },
      { label: 'Players present', value: '0', note: 'No records yet' },
      { label: 'Excused absences', value: '0', note: 'No records yet' },
    ];
  }

  const avg = sessions.value.reduce((sum, session) => sum + session.attendanceRate, 0) / sessions.value.length;

  return [
    { label: 'Sessions this week', value: String(sessions.value.length), note: 'Across active teams' },
    { label: 'Average attendance', value: `${avg.toFixed(0)}%`, note: 'Calculated from sessions' },
    { label: 'Players present', value: String(sessions.value.reduce((sum, session) => sum + session.totalPlayers, 0)), note: 'Current sample size' },
    { label: 'Excused absences', value: '0', note: 'Awaiting attendance inputs' },
  ];
});
</script>

<template>
  <section class="page-header">
    <div>
      <p class="eyebrow">Training and attendance</p>
      <h1>Weekly coaching overview</h1>
    </div>
    <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
  </section>

  <div v-if="pending" class="loading">Loading training data...</div>
  <div v-else-if="error" class="error">Unable to load training data.</div>

  <template v-else>
    <section class="stats-grid">
      <article v-for="item in attendanceSummary" :key="item.label" class="stat-card">
        <span>{{ item.label }}</span>
        <strong>{{ item.value }}</strong>
        <small>{{ item.note }}</small>
      </article>
    </section>

    <section class="panel">
      <div class="panel-header">
        <h2>Upcoming training sessions</h2>
      </div>

      <div v-if="sessions?.length" class="session-list">
        <div v-for="session in sessions" :key="session.id" class="session-card">
          <div class="session-head">
            <div>
              <strong>{{ session.focus }}</strong>
              <span>{{ session.teamName }}</span>
            </div>
            <span class="chip">{{ new Date(session.sessionDate).toLocaleDateString() }}</span>
          </div>

          <div class="session-meta">
            <span>{{ session.startTime }}</span>
            <span>{{ session.durationMinutes }} mins</span>
            <span>{{ session.coachName || 'Coach unassigned' }}</span>
          </div>

          <p>{{ session.notes || 'No notes recorded.' }}</p>
          <div class="attendance-rate">
            Attendance: <strong>{{ session.attendanceRate }}%</strong>
          </div>
        </div>
      </div>

      <div v-else class="empty-state">
        No training sessions have been created yet.
      </div>
    </section>
  </template>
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

.secondary-action {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: 0.8rem 1rem;
  border-radius: 0.8rem;
  background: rgba(148, 163, 184, 0.08);
  color: #e2e8f0;
  text-decoration: none;
}

.stats-grid {
  display: grid;
  gap: 1.25rem;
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

.panel {
  padding: 1.25rem;
}

.panel-header {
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
  border: 1px solid rgba(148, 163, 184, 0.16);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.55);
}

.session-head,
.session-meta {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 0.75rem;
}

.session-head strong {
  color: #f8fafc;
}

.session-head span,
.session-meta span,
.attendance-rate,
.empty-state,
.loading,
.error {
  color: #cbd5e1;
}

.chip {
  padding: 0.35rem 0.6rem;
  border-radius: 999px;
  background: rgba(134, 239, 172, 0.15);
  color: #86efac;
  font-size: 0.75rem;
}

.empty-state,
.loading,
.error {
  padding: 1rem 0;
}
</style>
