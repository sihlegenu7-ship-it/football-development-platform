<script setup lang="ts">
import {
  createTrainingSession,
  describeApiError,
  fetchTeams,
  fetchTrainingSessions,
  updateTrainingSession,
} from '~/services/apiService';
import type { TeamSummary, TrainingSessionSummary } from '~/types/api';

// Mirrors the server-side limits in TrainingManagementRules; the API remains the authority.
const FOCUS_MAX_LENGTH = 200;
const NOTES_MAX_LENGTH = 1000;
const MAX_DURATION_MINUTES = 24 * 60;

const { data: sessions, pending, error, refresh } = await useAsyncData('training-sessions', () => fetchTrainingSessions());
const { data: teams, pending: teamsPending, error: teamsError } = await useAsyncData('training-teams', () => fetchTeams());

// The header's section picker narrows sessions, stats and the team list to one age group.
const { section, teamIdsIn, inSection } = useSection();
const sectionTeamIds = computed(() => teamIdsIn(teams.value));

const sessionList = computed<TrainingSessionSummary[]>(() =>
  (sessions.value ?? []).filter((session) => inSection(sectionTeamIds.value, session.teamId)));
const activeTeams = computed<TeamSummary[]>(() =>
  (teams.value ?? []).filter((team) => team.isActive && inSection(sectionTeamIds.value, team.id)));

const today = () => new Date().toISOString().slice(0, 10);
const toDateInput = (value: string) => value.slice(0, 10);

const summaryCards = computed(() => {
  const list = sessionList.value;
  const withRecords = list.filter((session) => session.totalPlayers > 0);
  const average = withRecords.length
    ? withRecords.reduce((sum, session) => sum + session.attendanceRate, 0) / withRecords.length
    : 0;

  return [
    { label: 'Training sessions', value: String(list.length), note: 'Recorded sessions' },
    { label: 'Upcoming', value: String(list.filter((session) => toDateInput(session.sessionDate) >= today()).length), note: 'Today or later' },
    { label: 'Average attendance', value: withRecords.length ? `${average.toFixed(0)}%` : '—', note: 'Sessions with records' },
    { label: 'Attendance records', value: String(list.reduce((sum, session) => sum + session.totalPlayers, 0)), note: 'Player entries logged' },
  ];
});

// ---- Session create / edit ----
const showForm = ref(false);
const isSaving = ref(false);
const saveError = ref<string | null>(null);

const form = reactive({
  id: '',
  teamId: '',
  sessionDate: today(),
  startTime: '17:00',
  durationMinutes: 60,
  focus: '',
  notes: '',
});

const resetForm = () => {
  form.id = '';
  form.teamId = '';
  form.sessionDate = today();
  form.startTime = '17:00';
  form.durationMinutes = 60;
  form.focus = '';
  form.notes = '';
  showForm.value = false;
  saveError.value = null;
};

const startCreate = () => {
  if (showForm.value && !form.id) {
    resetForm();
    return;
  }

  resetForm();
  showForm.value = true;
};

const startEdit = (session: TrainingSessionSummary) => {
  form.id = session.id;
  form.teamId = session.teamId;
  form.sessionDate = toDateInput(session.sessionDate);
  form.startTime = session.startTime;
  form.durationMinutes = session.durationMinutes;
  form.focus = session.focus;
  form.notes = session.notes ?? '';
  showForm.value = true;
  saveError.value = null;
};

const validateSessionForm = (): string | null => {
  if (!form.id && !form.teamId) {
    return 'Select a team.';
  }

  if (!form.sessionDate) {
    return 'Session date is required.';
  }

  if (!/^([01]\d|2[0-3]):[0-5]\d$/.test(form.startTime)) {
    return 'Start time is required (00:00 to 23:59).';
  }

  if (!Number.isInteger(form.durationMinutes) || form.durationMinutes < 1 || form.durationMinutes > MAX_DURATION_MINUTES) {
    return `Duration must be between 1 and ${MAX_DURATION_MINUTES} minutes.`;
  }

  if (!form.focus.trim()) {
    return 'Training focus is required.';
  }

  if (form.focus.trim().length > FOCUS_MAX_LENGTH) {
    return `Training focus cannot be longer than ${FOCUS_MAX_LENGTH} characters.`;
  }

  if (form.notes.trim().length > NOTES_MAX_LENGTH) {
    return `Notes cannot be longer than ${NOTES_MAX_LENGTH} characters.`;
  }

  return null;
};

const submitSession = async () => {
  const validationError = validateSessionForm();
  if (validationError) {
    saveError.value = validationError;
    return;
  }

  isSaving.value = true;
  saveError.value = null;

  try {
    const payload = {
      sessionDate: `${form.sessionDate}T12:00:00Z`,
      startTime: form.startTime,
      durationMinutes: form.durationMinutes,
      focus: form.focus.trim(),
      notes: form.notes.trim() || null,
    };

    if (form.id) {
      await updateTrainingSession(form.id, payload);
    } else {
      await createTrainingSession({ ...payload, teamId: form.teamId });
    }

    await refresh();
    resetForm();
  } catch (failure) {
    saveError.value = describeApiError(failure, 'Unable to save the training session.');
  } finally {
    isSaving.value = false;
  }
};

</script>

<template>
  <div class="training-page">
  <section class="page-header">
    <div>
      <p class="eyebrow">Training and attendance</p>
      <h1>Weekly coaching overview</h1>
    </div>
    <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
  </section>

  <div v-if="pending || teamsPending" class="loading">Loading training data...</div>
  <div v-else-if="error || teamsError" class="error">Unable to load training data.</div>

  <template v-else>
    <section class="stats-grid">
      <article v-for="item in summaryCards" :key="item.label" class="stat-card">
        <span>{{ item.label }}</span>
        <strong>{{ item.value }}</strong>
        <small>{{ item.note }}</small>
      </article>
    </section>

    <section class="panel create-panel">
      <div class="panel-header">
        <h2>{{ form.id ? 'Edit training session' : 'Training sessions' }}</h2>
        <button type="button" class="link-button" @click="startCreate()">
          {{ showForm && !form.id ? 'Close' : 'Add session' }}
        </button>
      </div>

      <form v-if="showForm" class="session-form" novalidate @submit.prevent="submitSession">
        <div class="form-grid">
          <label>
            Team
            <select v-model="form.teamId" :disabled="Boolean(form.id)">
              <option value="">Select a team</option>
              <option v-for="team in activeTeams" :key="team.id" :value="team.id">
                {{ team.name }} · {{ team.ageGroup }}
              </option>
              <option v-if="form.id && !activeTeams.some((team) => team.id === form.teamId)" :value="form.teamId">
                Current team (inactive)
              </option>
            </select>
            <small v-if="form.id" class="hint">The team cannot change after creation so attendance stays with the right squad.</small>
          </label>
          <label>
            Session date
            <input v-model="form.sessionDate" type="date" required >
          </label>
          <label>
            Start time
            <input v-model="form.startTime" type="time" required >
          </label>
          <label>
            Duration (minutes)
            <input v-model.number="form.durationMinutes" type="number" min="1" :max="MAX_DURATION_MINUTES" required >
          </label>
        </div>

        <label>
          Training focus
          <input v-model="form.focus" type="text" :maxlength="FOCUS_MAX_LENGTH" placeholder="Session focus" required >
        </label>

        <label>
          Notes
          <textarea v-model="form.notes" rows="3" :maxlength="NOTES_MAX_LENGTH" placeholder="Optional session notes"/>
        </label>

        <div v-if="saveError" class="error-box" role="alert">{{ saveError }}</div>

        <div class="form-actions">
          <button v-if="form.id" type="button" class="mini-button" :disabled="isSaving" @click="resetForm()">Cancel</button>
          <button type="submit" class="primary-button" :disabled="isSaving">
            {{ isSaving ? 'Saving...' : form.id ? 'Update session' : 'Save session' }}
          </button>
        </div>
      </form>
    </section>

    <section class="panel">
      <div class="panel-header">
        <h2>Sessions</h2>
      </div>

      <div v-if="sessionList.length" class="session-list">
        <div v-for="session in sessionList" :key="session.id" class="session-card">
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

          <div class="session-footer">
            <div class="attendance-rate">
              Attendance:
              <strong>{{ session.totalPlayers ? `${session.attendanceRate}%` : 'Not recorded' }}</strong>
              <small v-if="session.totalPlayers">({{ session.totalPlayers }} recorded)</small>
            </div>
            <div class="action-cell">
              <button type="button" class="mini-button" @click="startEdit(session)">Edit</button>
              <NuxtLink :to="`/attendance/${session.id}`" class="mini-button accent">Take attendance</NuxtLink>
            </div>
          </div>

        </div>
      </div>

      <div v-else class="empty-state">
        {{ section ? `No training sessions for ${section} yet.` : 'No training sessions have been created yet.' }}
      </div>
    </section>
  </template>
  </div>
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
  color: var(--brand-light);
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
.link-button,
.primary-button,
.mini-button {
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
  color: var(--brand-light);
}

.primary-button {
  padding: 0.8rem 1.2rem;
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
}

.mini-button {
  padding: 0.5rem 0.75rem;
  background: rgba(148, 163, 184, 0.12);
  color: #e2e8f0;
}

.mini-button.accent,
.mini-button.status-button.active {
  background: rgba(var(--brand-rgb), 0.18);
  color: var(--brand-pale);
}

button:disabled {
  opacity: 0.6;
  cursor: not-allowed;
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

.create-panel {
  margin-bottom: 1.5rem;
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

.session-form {
  display: grid;
  gap: 1rem;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
  gap: 1rem;
}

label {
  display: grid;
  gap: 0.5rem;
  color: #cbd5e1;
  font-size: 0.9rem;
}

input,
textarea,
select {
  width: 100%;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 0.8rem;
  padding: 0.8rem 0.9rem;
  background: rgba(15, 23, 42, 0.6);
  color: #f8fafc;
}

input::placeholder,
textarea::placeholder {
  color: #94a3b8;
}

.hint {
  display: block;
  color: #94a3b8;
  font-size: 0.8rem;
}

.form-actions {
  display: flex;
  justify-content: flex-end;
  gap: 0.75rem;
}

.error-box {
  padding: 0.7rem 0.9rem;
  border-radius: 0.7rem;
  background: rgba(239, 68, 68, 0.08);
  color: #fca5a5;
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

.session-card.selected {
  border-color: rgba(var(--brand-rgb), 0.45);
}

.session-head,
.session-meta,
.session-footer {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 0.75rem;
  flex-wrap: wrap;
}

.session-head strong {
  color: #f8fafc;
}

.session-head span,
.session-meta span,
.session-card p,
.attendance-rate,
.empty-state,
.loading,
.error {
  color: #cbd5e1;
}

.attendance-rate small {
  color: #94a3b8;
}

.action-cell {
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;
}

.attendance-panel {
  margin-top: 0.5rem;
  padding-top: 0.75rem;
  border-top: 1px solid rgba(148, 163, 184, 0.16);
  overflow-x: auto;
}

table {
  width: 100%;
  border-collapse: collapse;
  color: #e2e8f0;
}

th,
td {
  padding: 0.7rem 0.6rem;
  border-bottom: 1px solid rgba(148, 163, 184, 0.16);
  text-align: left;
  vertical-align: middle;
}

th {
  color: #94a3b8;
  font-size: 0.8rem;
  letter-spacing: 0.08em;
  text-transform: uppercase;
}

.chip {
  padding: 0.35rem 0.6rem;
  border-radius: 999px;
  background: rgba(var(--brand-light-rgb), 0.15);
  color: var(--brand-light);
  font-size: 0.75rem;
  white-space: nowrap;
}

.chip.absent {
  background: rgba(239, 68, 68, 0.12);
  color: #fca5a5;
}

.chip.excused {
  background: rgba(234, 179, 8, 0.14);
  color: #fde68a;
}

.chip.pending {
  background: rgba(148, 163, 184, 0.12);
  color: #cbd5e1;
}

.empty-state,
.loading,
.error {
  padding: 1rem 0;
}
</style>
