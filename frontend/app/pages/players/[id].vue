<script setup lang="ts">
const route = useRoute();
const playerId = Number(route.params.id);

const players = [
  {
    id: 1,
    name: 'Liam Smith',
    age: 15,
    team: 'U15 Blue',
    position: 'Central Midfielder',
    preferredFoot: 'Right',
    joinDate: '2024-04-02',
    attendance: 95,
    status: 'On track',
    progress: 82,
    recentAssessment: 'Strong passing tempo and good decision-making under pressure.',
    developmentSummary: 'Consistent with the team setup and improving in game control.',
  },
  {
    id: 2,
    name: 'Joshua Nkosi',
    age: 14,
    team: 'U15 Gold',
    position: 'Right Winger',
    preferredFoot: 'Right',
    joinDate: '2023-09-12',
    attendance: 90,
    status: 'Improving',
    progress: 74,
    recentAssessment: 'Increased work rate in transition moments and wider pressing actions.',
    developmentSummary: 'Now more aggressive in attacking movement and recovery work.',
  },
  {
    id: 3,
    name: 'Aiden Morel',
    age: 16,
    team: 'U17 Gold',
    position: 'Centre Back',
    preferredFoot: 'Left',
    joinDate: '2022-11-18',
    attendance: 88,
    status: 'Focus area',
    progress: 68,
    recentAssessment: 'Needs more composure when defending in crowded spaces.',
    developmentSummary: 'Good positional awareness but still working on defensive timing.',
  },
  {
    id: 4,
    name: 'Mpho Dlamini',
    age: 13,
    team: 'U13 Red',
    position: 'Striker',
    preferredFoot: 'Right',
    joinDate: '2024-06-07',
    attendance: 97,
    status: 'On track',
    progress: 89,
    recentAssessment: 'Excellent finishing rhythm and willingness to press the back line.',
    developmentSummary: 'High-energy striker profile with strong attacking intent.',
  },
];

const player = computed(() => players.find((item) => item.id === playerId) ?? players[0]);

const developmentHistory = [
  { label: 'Technical', value: 76 },
  { label: 'Tactical', value: 71 },
  { label: 'Physical', value: 83 },
  { label: 'Mental', value: 79 },
];

const developmentGoals = [
  { name: 'First touch control', current: 72, target: 85 },
  { name: 'Pressing intensity', current: 64, target: 80 },
  { name: 'Decision-making', current: 78, target: 88 },
];

const recentMatches = [
  { opponent: 'Harbour City', result: 'Win 3-1', minutes: '90 mins' },
  { opponent: 'Atlantic FC', result: 'Draw 2-2', minutes: '78 mins' },
  { opponent: 'City Rangers', result: 'Loss 1-2', minutes: '90 mins' },
];

const statusClass = (status: string) => status.toLowerCase().replace(/\s+/g, '-');
</script>

<template>
  <section class="page-header">
    <div>
      <p class="eyebrow">Player profile</p>
      <h1>{{ player.name }}</h1>
    </div>
    <div class="header-actions">
      <NuxtLink to="/players" class="secondary-action">Back to players</NuxtLink>
      <NuxtLink to="/" class="primary-action">Dashboard</NuxtLink>
    </div>
  </section>

  <section class="overview-grid">
    <article class="panel hero-panel">
      <div class="identity-block">
        <div class="avatar">{{ player.name.split(' ').map((part) => part[0]).slice(0, 2).join('') }}</div>
        <div>
          <p class="meta-label">Current team</p>
          <h2>{{ player.team }}</h2>
          <span class="status-pill" :class="statusClass(player.status)">{{ player.status }}</span>
        </div>
      </div>

      <div class="summary-grid">
        <div>
          <label>Age</label>
          <strong>{{ player.age }}</strong>
        </div>
        <div>
          <label>Position</label>
          <strong>{{ player.position }}</strong>
        </div>
        <div>
          <label>Preferred foot</label>
          <strong>{{ player.preferredFoot }}</strong>
        </div>
        <div>
          <label>Joined</label>
          <strong>{{ player.joinDate }}</strong>
        </div>
      </div>
    </article>

    <article class="panel summary-panel">
      <div class="panel-header">
        <h2>Development summary</h2>
      </div>
      <p>{{ player.developmentSummary }}</p>
      <div class="progress-row">
        <span>Progress</span>
        <strong>{{ player.progress }}%</strong>
      </div>
      <div class="progress-bar">
        <span :style="{ width: `${player.progress}%` }" />
      </div>
    </article>
  </section>

  <section class="content-grid">
    <article class="panel">
      <div class="panel-header">
        <h2>Assessment history</h2>
      </div>

      <div class="history-list">
        <div v-for="item in developmentHistory" :key="item.label" class="history-item">
          <div class="history-label-row">
            <span>{{ item.label }}</span>
            <strong>{{ item.value }}/100</strong>
          </div>
          <div class="progress-bar small-bar">
            <span :style="{ width: `${item.value}%` }" />
          </div>
        </div>
      </div>
    </article>

    <article class="panel">
      <div class="panel-header">
        <h2>Recent assessment</h2>
      </div>
      <p class="assessment-text">{{ player.recentAssessment }}</p>
    </article>
  </section>

  <section class="content-grid lower-grid">
    <article class="panel">
      <div class="panel-header">
        <h2>Development goals</h2>
      </div>

      <div v-for="goal in developmentGoals" :key="goal.name" class="goal-item">
        <div class="goal-head">
          <strong>{{ goal.name }}</strong>
          <span>{{ goal.current }}/{{ goal.target }}</span>
        </div>
        <div class="progress-bar small-bar">
          <span :style="{ width: `${(goal.current / goal.target) * 100}%` }" />
        </div>
      </div>
    </article>

    <article class="panel">
      <div class="panel-header">
        <h2>Recent matches</h2>
      </div>

      <ul class="match-list">
        <li v-for="match in recentMatches" :key="match.opponent">
          <div>
            <strong>{{ match.opponent }}</strong>
            <small>{{ match.result }}</small>
          </div>
          <span>{{ match.minutes }}</span>
        </li>
      </ul>
    </article>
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
  font-size: clamp(2.2rem, 5vw, 3rem);
}

.header-actions {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.secondary-action,
.primary-action {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: 0.8rem 1rem;
  border-radius: 0.8rem;
  text-decoration: none;
  font-weight: 700;
}

.secondary-action {
  background: rgba(148, 163, 184, 0.08);
  color: #e2e8f0;
}

.primary-action {
  background: linear-gradient(135deg, #22c55e, #16a34a);
  color: #052e16;
}

.overview-grid,
.content-grid {
  display: grid;
  gap: 1.25rem;
}

.overview-grid {
  grid-template-columns: 1.5fr 1fr;
  margin-bottom: 1.25rem;
}

.content-grid {
  grid-template-columns: 1.3fr 0.7fr;
  margin-bottom: 1.25rem;
}

.lower-grid {
  grid-template-columns: 1.2fr 0.8fr;
}

.panel {
  padding: 1.25rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1.1rem;
  background: rgba(15, 23, 42, 0.72);
}

.panel-header {
  margin-bottom: 0.9rem;
}

.panel-header h2 {
  margin: 0;
  color: #f8fafc;
}

.identity-block {
  display: flex;
  align-items: center;
  gap: 1rem;
  margin-bottom: 1.25rem;
}

.avatar {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 64px;
  height: 64px;
  border-radius: 50%;
  background: linear-gradient(135deg, #22c55e, #16a34a);
  color: #052e16;
  font-weight: 800;
}

.meta-label {
  margin: 0 0 0.25rem;
  color: #94a3b8;
  text-transform: uppercase;
  letter-spacing: 0.08em;
  font-size: 0.72rem;
}

.identity-block h2 {
  margin: 0 0 0.6rem;
  color: #f8fafc;
}

.summary-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
  gap: 1rem;
}

.summary-grid label {
  display: block;
  margin-bottom: 0.3rem;
  color: #94a3b8;
  font-size: 0.72rem;
  letter-spacing: 0.07em;
  text-transform: uppercase;
}

.summary-grid strong,
.progress-row strong,
.goal-head span,
.match-list span,
.assessment-text {
  color: #f8fafc;
}

.summary-panel p,
.assessment-text,
.match-list small,
.goal-head {
  color: #cbd5e1;
}

.progress-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  margin-top: 1rem;
}

.progress-bar {
  width: 100%;
  height: 0.75rem;
  overflow: hidden;
  border-radius: 9999px;
  background: rgba(148, 163, 184, 0.15);
  margin-top: 0.7rem;
}

.small-bar {
  height: 0.6rem;
}

.progress-bar span {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: linear-gradient(90deg, #22c55e, #38bdf8);
}

.history-list,
.goal-item,
.match-list {
  display: grid;
  gap: 0.9rem;
}

.history-item {
  display: grid;
  gap: 0.5rem;
}

.history-label-row,
.goal-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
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

.status-pill.on-track {
  background: rgba(34, 197, 94, 0.14);
  color: #86efac;
}

.status-pill.improving {
  background: rgba(59, 130, 246, 0.14);
  color: #93c5fd;
}

.status-pill.focus-area {
  background: rgba(251, 191, 36, 0.15);
  color: #fcd34d;
}

.match-list {
  list-style: none;
  padding: 0;
  margin: 0;
}

.match-list li {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  padding: 0.7rem 0.8rem;
  border: 1px solid rgba(148, 163, 184, 0.15);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.55);
}

.match-list strong {
  display: block;
  color: #f8fafc;
}

@media (max-width: 760px) {
  .page-header,
  .overview-grid,
  .content-grid,
  .lower-grid {
    display: grid;
    grid-template-columns: 1fr;
  }

  .header-actions {
    width: 100%;
    display: grid;
    grid-template-columns: 1fr 1fr;
  }
}
</style>
