<script setup lang="ts">
import {
  createTrainingSession,
  describeApiError,
  fetchPlayers,
  fetchTeams,
  fetchTrainingAttendance,
  fetchTrainingSessions,
  recordTrainingAttendance,
  updateTrainingSession,
} from '~/services/apiService';
import type { AttendanceStatus, TeamSummary, TrainingAttendanceRow, TrainingSessionSummary } from '~/types/api';

// Mirrors the server-side limits in TrainingManagementRules; the API remains the authority.
const FOCUS_MAX_LENGTH = 200;
const NOTES_MAX_LENGTH = 1000;
const ATTENDANCE_NOTES_MAX_LENGTH = 500;
const MAX_DURATION_MINUTES = 24 * 60;
const ATTENDANCE_STATUSES: AttendanceStatus[] = ['Present', 'Absent', 'Excused'];

const { data: sessions, pending, error, refresh } = await useAsyncData('training-sessions', () => fetchTrainingSessions());
const { data: teams, pending: teamsPending, error: teamsError } = await useAsyncData('training-teams', () => fetchTeams());
const { data: players, pending: playersPending, error: playersError } = await useAsyncData('training-players', () => fetchPlayers());

const sessionList = computed<TrainingSessionSummary[]>(() => sessions.value ?? []);
const activeTeams = computed<TeamSummary[]>(() => (teams.value ?? []).filter((team) => team.isActive));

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

// ---- Attendance recording ----
const selectedSession = ref<TrainingSessionSummary | null>(null);
const attendanceRows = ref<TrainingAttendanceRow[]>([]);
const attendanceLoading = ref(false);
const attendanceError = ref<string | null>(null);
const savingPlayerId = ref<string | null>(null);
const rowErrors = ref<Record<string, string>>({});
const notesDraft = ref<Record<string, string>>({});

interface RosterEntry {
  playerId: string;
  name: string;
  status: AttendanceStatus | null;
  historyOnly: boolean;
}

// Active players currently in the session's team, plus anyone who already has a record
// (for example after a transfer) so historical attendance stays visible and correctable.
const roster = computed<RosterEntry[]>(() => {
  const session = selectedSession.value;
  if (!session) {
    return [];
  }

  const recorded = new Map(attendanceRows.value.map((row) => [row.playerId, row]));
  const entries: RosterEntry[] = (players.value ?? [])
    .filter((player) => player.teamId === session.teamId && player.isActive)
    .map((player) => ({
      playerId: player.id,
      name: `${player.firstName} ${player.lastName}`,
      status: recorded.get(player.id)?.status ?? null,
      historyOnly: false,
    }));

  for (const row of attendanceRows.value) {
    if (!entries.some((entry) => entry.playerId === row.playerId)) {
      entries.push({ playerId: row.playerId, name: row.playerName, status: row.status, historyOnly: true });
    }
  }

  return entries.sort((a, b) => a.name.localeCompare(b.name));
});

const openAttendance = async (session: TrainingSessionSummary) => {
  if (selectedSession.value?.id === session.id) {
    selectedSession.value = null;
    return;
  }

  selectedSession.value = session;
  attendanceRows.value = [];
  attendanceError.value = null;
  attendanceLoading.value = true;
  rowErrors.value = {};
  notesDraft.value = {};

  try {
    attendanceRows.value = await fetchTrainingAttendance(session.id);
    notesDraft.value = Object.fromEntries(attendanceRows.value.map((row) => [row.playerId, row.notes ?? '']));
  } catch (failure) {
    attendanceError.value = describeApiError(failure, 'Unable to load attendance for this session.');
  } finally {
    attendanceLoading.value = false;
  }
};

const recordStatus = async (entry: RosterEntry, status: AttendanceStatus) => {
  const session = selectedSession.value;
  if (!session) {
    return;
  }

  const notes = (notesDraft.value[entry.playerId] ?? '').trim();
  if (notes.length > ATTENDANCE_NOTES_MAX_LENGTH) {
    rowErrors.value[entry.playerId] = `Notes cannot be longer than ${ATTENDANCE_NOTES_MAX_LENGTH} characters.`;
    return;
  }

  savingPlayerId.value = entry.playerId;
  rowErrors.value[entry.playerId] = '';

  try {
    const record = await recordTrainingAttendance({
      sessionId: session.id,
      playerId: entry.playerId,
      status,
      notes: notes || null,
    });

    const existing = attendanceRows.value.find((row) => row.playerId === entry.playerId);
    if (existing) {
      existing.status = record.status;
      existing.notes = record.notes ?? undefined;
    } else {
      attendanceRows.value.push({ id: record.id, playerId: entry.playerId, playerName: entry.name, status: record.status, notes: record.notes ?? undefined });
    }

    await refresh();
    selectedSession.value = sessionList.value.find((item) => item.id === session.id) ?? session;
  } catch (failure) {
    rowErrors.value[entry.playerId] = describeApiError(failure, 'Unable to record attendance.');
  } finally {
    savingPlayerId.value = null;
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

  <div v-if="pending || teamsPending || playersPending" class="loading">Loading training data...</div>
  <div v-else-if="error || teamsError || playersError" class="error">Unable to load training data.</div>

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
                {{ team.name }} · {{ team.academyName }}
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
        <div v-for="session in sessionList" :key="session.id" class="session-card" :class="{ selected: selectedSession?.id === session.id }">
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
              <button type="button" class="mini-button accent" @click="openAttendance(session)">
                {{ selectedSession?.id === session.id ? 'Hide attendance' : 'Take attendance' }}
              </button>
            </div>
          </div>

          <div v-if="selectedSession?.id === session.id" class="attendance-panel">
            <div v-if="attendanceLoading" class="loading">Loading attendance...</div>
            <div v-else-if="attendanceError" class="error-box" role="alert">{{ attendanceError }}</div>
            <div v-else-if="!roster.length" class="empty-state">No active players are assigned to this team yet.</div>

            <table v-else>
              <thead>
                <tr>
                  <th>Player</th>
                  <th>Status</th>
                  <th>Notes</th>
                  <th>Record</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="entry in roster" :key="entry.playerId">
                  <td>
                    {{ entry.name }}
                    <small v-if="entry.historyOnly" class="hint">No longer in this team · history kept</small>
                  </td>
                  <td>
                    <span class="chip" :class="entry.status ? entry.status.toLowerCase() : 'pending'">
                      {{ entry.status || 'Not recorded' }}
                    </span>
                  </td>
                  <td>
                    <input v-model="notesDraft[entry.playerId]" type="text" :maxlength="ATTENDANCE_NOTES_MAX_LENGTH" placeholder="Optional note" >
                  </td>
                  <td>
                    <div class="action-cell">
                      <button
                        v-for="status in ATTENDANCE_STATUSES"
                        :key="status"
                        type="button"
                        class="mini-button status-button"
                        :class="{ active: entry.status === status }"
                        :disabled="savingPlayerId === entry.playerId"
                        @click="recordStatus(entry, status)"
                      >
                        {{ status }}
                      </button>
                    </div>
                    <small v-if="savingPlayerId === entry.playerId" class="hint">Saving...</small>
                    <div v-if="rowErrors[entry.playerId]" class="error-box" role="alert">{{ rowErrors[entry.playerId] }}</div>
                  </td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>
      </div>

      <div v-else class="empty-state">
        No training sessions have been created yet.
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
  color: #86efac;
}

.primary-button {
  padding: 0.8rem 1.2rem;
  background: linear-gradient(135deg, #22c55e, #16a34a);
  color: #052e16;
}

.mini-button {
  padding: 0.5rem 0.75rem;
  background: rgba(148, 163, 184, 0.12);
  color: #e2e8f0;
}

.mini-button.accent,
.mini-button.status-button.active {
  background: rgba(34, 197, 94, 0.18);
  color: #bbf7d0;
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
  border-color: rgba(34, 197, 94, 0.45);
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
  background: rgba(134, 239, 172, 0.15);
  color: #86efac;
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
