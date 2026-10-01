<script setup lang="ts">
const { apiBaseUrl } = useBackendConfig();

const platformHighlights = [
  'Academy administration',
  'Team and coach coordination',
  'Training and attendance tracking',
  'Player development visibility',
];

const platformFocus = [
  { label: 'Backend API', value: apiBaseUrl },
  { label: 'Status', value: 'Foundation ready' },
  { label: 'Scope', value: 'Issue #4' },
];
</script>

<template>
  <section class="hero">
    <p class="eyebrow">Grassroots Football Development Platform</p>
    <h1>Foundation for academy operations and player development</h1>
    <p class="summary">
      This Nuxt frontend is the starting point for a coach-first football academy platform.
      The current release focuses on a clean project foundation, API configuration, and a simple
      platform landing view.
    </p>

    <div class="status-panel">
      <div v-for="item in platformFocus" :key="item.label" class="status-item">
        <span>{{ item.label }}</span>
        <strong>{{ item.value }}</strong>
      </div>
    </div>
  </section>

  <section class="feature-grid">
    <article v-for="feature in platformHighlights" :key="feature" class="feature-card">
      <h2>{{ feature }}</h2>
      <p>
        The platform is being structured so future issues can add academy workflows, player dashboard
        views, progression tracking, and development reporting without reworking the foundation.
      </p>
    </article>
  </section>
</template>

<style scoped>
.hero {
  padding: 3rem 0 2rem;
}

.eyebrow {
  margin: 0 0 1rem;
  color: #86efac;
  font-size: 0.8rem;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
}

.hero h1 {
  margin: 0 0 1rem;
  max-width: 760px;
  font-size: clamp(2.4rem, 5vw, 4rem);
  line-height: 1.1;
  color: #f8fafc;
}

.summary {
  max-width: 72ch;
  margin: 0;
  color: #cbd5e1;
  font-size: 1.06rem;
  line-height: 1.7;
}

.status-panel {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  gap: 1rem;
  margin-top: 2rem;
}

.status-item {
  padding: 1rem 1.2rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1rem;
  background: rgba(15, 23, 42, 0.7);
}

.status-item span {
  display: block;
  margin-bottom: 0.4rem;
  color: #94a3b8;
  font-size: 0.82rem;
}

.status-item strong {
  color: #f8fafc;
  font-size: 1.05rem;
}

.feature-grid {
  display: grid;
  gap: 1.25rem;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
  margin-top: 2rem;
}

.feature-card {
  padding: 1.5rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1rem;
  background: rgba(15, 23, 42, 0.72);
  color: #e2e8f0;
}

.feature-card h2 {
  margin: 0 0 0.75rem;
  color: #f8fafc;
  font-size: 1.2rem;
}

.feature-card p {
  margin: 0;
  color: #cbd5e1;
  line-height: 1.7;
}
</style>
