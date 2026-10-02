<script setup lang="ts">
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
  },
];

const selectedPlayerId = ref(1);
const selectedPlayer = computed(() => players.find((player) => player.id === selectedPlayerId.value) ?? players[0]);

const statusClass = (status: string) => status.toLowerCase().replace(/\s+/g, '-');
</script>

<template>
  <section class="page-header">
    <div>
      <p class="eyebrow">Player management</p>
      <h1>Player overview</h1>
    </div>
    <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
  </section>

  <section class="player-layout">
    <aside class="panel">
      <div class="panel-header">
        <h2>Players</h2>
        <span>{{ players.length }} total</span>
      </div>

      <div class="player-list">
        <button
          v-for="player in players"
          :key="player.id"
          type="button"
          class="player-item"
          :class="{ active: player.id === selectedPlayerId }"
          @click="selectedPlayerId = player.id"
        >
          <div>
            <strong>{{ player.name }}</strong>
            <small>{{ player.team }}</small>
          </div>
          <span>{{ player.attendance }}%</span>
        </button>
      </div>
    </aside>

    <article class="panel profile-panel">
      <div class="panel-header">
        <h2>{{ selectedPlayer.name }}</h2>
        <span class="status-pill" :class="statusClass(selectedPlayer.status)">
          {{ selectedPlayer.status }}
        </span>
      </div>

      <div class="profile-grid">
        <div>
          <label>Team</label>
          <strong>{{ selectedPlayer.team }}</strong>
        </div>
        <div>
          <label>Position</label>
          <strong>{{ selectedPlayer.position }}</strong>
        </div>
        <div>
          <label>Preferred foot</label>
          <strong>{{ selectedPlayer.preferredFoot }}</strong>
        </div>
        <div>
          <label>Join date</label>
          <strong>{{ selectedPlayer.joinDate }}</strong>
        </div>
      </div>

      <div class="progress-card">
        <div class="progress-title-row">
          <span>Development progress</span>
          <strong>{{ selectedPlayer.progress }}%</strong>
        </div>
        <div class="progress-bar">
          <span :style="{ width: `${selectedPlayer.progress}%` }" />
        </div>
      </div>

      <div class="profile-actions">
        <NuxtLink :to="`/players/${selectedPlayer.id}`" class="primary-link">View full profile</NuxtLink>
      </div>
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

.secondary-action,
.primary-link {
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

.primary-link {
  background: linear-gradient(135deg, #22c55e, #16a34a);
  color: #052e16;
}

.player-layout {
  display: grid;
  grid-template-columns: minmax(300px, 360px) minmax(0, 1fr);
  gap: 1.25rem;
}

.panel {
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1.1rem;
  background: rgba(15, 23, 42, 0.72);
  padding: 1.25rem;
}

.panel-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  margin-bottom: 1rem;
}

.panel-header h2,
.panel-header span {
  margin: 0;
  color: #f8fafc;
}

.player-list {
  display: grid;
  gap: 0.8rem;
}

.player-item {
  display: flex;
  align-items: center;
  justify-content: space-between;
  width: 100%;
  padding: 0.9rem 1rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.55);
  color: #e2e8f0;
  text-align: left;
  cursor: pointer;
}

.player-item.active {
  border-color: rgba(134, 239, 172, 0.8);
  background: rgba(34, 197, 94, 0.1);
}

.player-item strong,
.player-item small,
.player-item span {
  display: block;
}

.player-item small {
  margin-top: 0.2rem;
  color: #cbd5e1;
}

.profile-panel {
  min-height: 360px;
}

.profile-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  gap: 1rem;
  margin-top: 1rem;
}

.profile-grid label {
  display: block;
  margin-bottom: 0.35rem;
  color: #94a3b8;
  font-size: 0.76rem;
  letter-spacing: 0.06em;
  text-transform: uppercase;
}

.profile-grid strong {
  color: #f8fafc;
}

.progress-card {
  margin-top: 1.5rem;
  padding: 1rem;
  border: 1px solid rgba(148, 163, 184, 0.18);
  border-radius: 1rem;
  background: rgba(15, 23, 42, 0.5);
}

.progress-title-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  margin-bottom: 0.75rem;
  color: #cbd5e1;
}

.progress-title-row strong {
  color: #f8fafc;
}

.progress-bar {
  width: 100%;
  height: 0.75rem;
  overflow: hidden;
  border-radius: 9999px;
  background: rgba(148, 163, 184, 0.15);
}

.progress-bar span {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: linear-gradient(90deg, #22c55e, #38bdf8);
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

.profile-actions {
  margin-top: 1.5rem;
}

@media (max-width: 760px) {
  .page-header,
  .player-layout {
    display: grid;
    grid-template-columns: 1fr;
  }

  .secondary-action,
  .primary-link {
    width: 100%;
  }
}
</style>
