<script setup lang="ts">
import {
  describeApiError,
  fetchPlayers,
  fetchTrainingAttendance,
  fetchTrainingSession,
  recordTrainingAttendance,
} from '~/services/apiService';
import type { AttendanceStatus, PlayerSummary, TrainingAttendanceRow, TrainingSessionSummary } from '~/types/api';

// A phone-first register for one training session: one tap per player, saved straight away.
const route = useRoute();
const sessionId = computed(() => String(route.params.sessionId));

const NOTES_MAX_LENGTH = 500;
const STATUSES: { value: AttendanceStatus; label: string; short: string }[] = [
  { value: 'Present', label: 'Present', short: '✓' },
  { value: 'Absent', label: 'Absent', short: '✗' },
  { value: 'Excused', label: 'Excused', short: '–' },
];

type Loaded = { session: TrainingSessionSummary; players: PlayerSummary[]; rows: TrainingAttendanceRow[] };

const { data, pending, error } = await useAsyncData<Loaded>(
  () => `attendance-${sessionId.value}`,
  async () => {
    const [session, players, rows] = await Promise.all([
      fetchTrainingSession(sessionId.value),
      fetchPlayers(),
      fetchTrainingAttendance(sessionId.value),
    ]);
    return { session, players, rows };
  },
);

const session = computed(() => data.value?.session ?? null);

interface Mark { status: AttendanceStatus | null; notes: string }
const marks = ref<Record<string, Mark>>({});
const historyOnly = ref<Record<string, string>>({});

// Start from what is already recorded.
watch(data, (loaded) => {
  if (!loaded) return;
  const next: Record<string, Mark> = {};
  const history: Record<string, string> = {};
  for (const player of loaded.players) {
    if (player.isActive && player.teamId === loaded.session.teamId) {
      next[player.id] = { status: null, notes: '' };
    }
  }
  for (const row of loaded.rows) {
    if (!next[row.playerId]) history[row.playerId] = row.playerName;
    next[row.playerId] = { status: row.status, notes: row.notes ?? '' };
  }
  marks.value = next;
  historyOnly.value = history;
}, { immediate: true });

const names = computed(() => {
  const map = new Map<string, string>();
  for (const player of data.value?.players ?? []) map.set(player.id, `${player.firstName} ${player.lastName}`.trim());
  for (const [id, name] of Object.entries(historyOnly.value)) map.set(id, name);
  return map;
});

// Current team first (by name), then players who have moved on but have a record here.
const roster = computed(() => Object.keys(marks.value)
  .map(id => ({ id, name: names.value.get(id) ?? 'Unknown player', moved: id in historyOnly.value }))
  .sort((a, b) => Number(a.moved) - Number(b.moved) || a.name.localeCompare(b.name)));

const counts = computed(() => {
  const all = Object.values(marks.value);
  return {
    Present: all.filter(m => m.status === 'Present').length,
    Absent: all.filter(m => m.status === 'Absent').length,
    Excused: all.filter(m => m.status === 'Excused').length,
    unmarked: all.filter(m => !m.status).length,
  };
});

// ---- Saving ----
const saving = ref<Record<string, boolean>>({});
const saved = ref<Record<string, boolean>>({});
const rowErrors = ref<Record<string, string>>({});
const noteOpen = ref<Record<string, boolean>>({});

async function save(playerId: string, status: AttendanceStatus) {
  const mark = marks.value[playerId];
  if (!mark) return;
  const notes = mark.notes.trim();
  if (notes.length > NOTES_MAX_LENGTH) {
    rowErrors.value[playerId] = `Notes cannot be longer than ${NOTES_MAX_LENGTH} characters.`;
    return false;
  }

  const previous = mark.status;
  mark.status = status; // show the tap at once; put it back if saving fails
  saving.value[playerId] = true;
  saved.value[playerId] = false;
  rowErrors.value[playerId] = '';
  try {
    const record = await recordTrainingAttendance({ sessionId: sessionId.value, playerId, status, notes: notes || null });
    mark.status = record.status;
    saved.value[playerId] = true;
    return true;
  }
  catch (failure) {
    mark.status = previous;
    const code = (failure as { statusCode?: number } | null)?.statusCode;
    rowErrors.value[playerId] = code === 403
      ? 'You can only take attendance for a team you coach.'
      : describeApiError(failure, 'Not saved. Check your connection and tap again.');
    return false;
  }
  finally {
    saving.value[playerId] = false;
  }
}

// A note is saved with the player's mark; if they are already marked, save it now.
async function saveNote(playerId: string) {
  const mark = marks.value[playerId];
  if (mark?.status) await save(playerId, mark.status);
}

const bulkSaving = ref(false);
const bulkMessage = ref('');

async function markRestPresent() {
  const pendingIds = roster.value.filter(entry => !entry.moved && !marks.value[entry.id]?.status).map(entry => entry.id);
  if (!pendingIds.length) return;
  bulkSaving.value = true;
  bulkMessage.value = '';
  let failed = 0;
  for (const id of pendingIds) {
    if (!(await save(id, 'Present'))) failed += 1;
  }
  bulkSaving.value = false;
  bulkMessage.value = failed
    ? `${pendingIds.length - failed} marked present; ${failed} not saved. Tap those players again.`
    : `${pendingIds.length} marked present.`;
}

function formatWhen(item: TrainingSessionSummary) {
  const date = new Date(item.sessionDate);
  const day = Number.isNaN(date.getTime())
    ? item.sessionDate
    : date.toLocaleDateString('en-ZA', { weekday: 'short', day: 'numeric', month: 'short' });
  return `${day} · ${item.startTime.slice(0, 5)} · ${item.durationMinutes} min`;
}
</script>

<template>
  <div class="register">
    <NuxtLink to="/training" class="back-link">← Training</NuxtLink>

    <p v-if="pending && !data" class="panel muted">Loading the register…</p>
    <p v-else-if="error" class="panel muted">{{ describeApiError(error, 'Could not load this session.') }}</p>

    <template v-else-if="session">
      <header class="register-header">
        <p class="eyebrow">Attendance · {{ session.teamName }}</p>
        <h1>{{ session.focus }}</h1>
        <p class="when">{{ formatWhen(session) }}</p>
      </header>

      <p v-if="!roster.length" class="panel muted">
        No active players are in {{ session.teamName }} yet. Add players to the team first.
      </p>

      <template v-else>
        <div class="bulk-row">
          <button
            v-if="counts.unmarked"
            type="button"
            class="bulk-button"
            :disabled="bulkSaving"
            @click="markRestPresent"
          >
            {{ bulkSaving ? 'Saving…' : `Mark the other ${counts.unmarked} present` }}
          </button>
          <p v-if="bulkMessage" class="bulk-message" role="status">{{ bulkMessage }}</p>
        </div>

        <ul class="roster">
          <li v-for="entry in roster" :key="entry.id" class="player-row" :class="marks[entry.id]?.status?.toLowerCase()">
            <div class="player-line">
              <strong>{{ entry.name }}</strong>
              <span v-if="saving[entry.id]" class="state">Saving…</span>
              <span v-else-if="saved[entry.id]" class="state ok">Saved ✓</span>
            </div>
            <small v-if="entry.moved" class="muted">No longer in this team · record kept</small>

            <div class="status-buttons" role="group" :aria-label="`Attendance for ${entry.name}`">
              <button
                v-for="option in STATUSES"
                :key="option.value"
                type="button"
                class="status-button"
                :class="[option.value.toLowerCase(), { chosen: marks[entry.id]?.status === option.value }]"
                :aria-pressed="marks[entry.id]?.status === option.value"
                :disabled="saving[entry.id] || bulkSaving"
                @click="save(entry.id, option.value)"
              >
                <span aria-hidden="true">{{ option.short }}</span> {{ option.label }}
              </button>
            </div>

            <button v-if="!noteOpen[entry.id] && !marks[entry.id]?.notes" type="button" class="note-link" @click="noteOpen[entry.id] = true">
              + Add note
            </button>
            <input
              v-else-if="marks[entry.id]"
              v-model="marks[entry.id]!.notes"
              class="note-input"
              type="text"
              :maxlength="NOTES_MAX_LENGTH"
              placeholder="Note (saved with the mark)"
              @blur="saveNote(entry.id)"
            >

            <p v-if="rowErrors[entry.id]" class="row-error" role="alert">{{ rowErrors[entry.id] }}</p>
          </li>
        </ul>

        <footer class="tally" aria-live="polite">
          <span class="present">{{ counts.Present }} present</span>
          <span class="absent">{{ counts.Absent }} absent</span>
          <span class="excused">{{ counts.Excused }} excused</span>
          <span v-if="counts.unmarked" class="unmarked">{{ counts.unmarked }} not marked</span>
          <NuxtLink to="/training" class="done-link">Done</NuxtLink>
        </footer>
      </template>
    </template>
  </div>
</template>

<style scoped>
.register {
  max-width: 720px;
  margin: 0 auto;
  padding-bottom: 5.5rem;
}

.back-link {
  display: inline-block;
  margin-bottom: 1rem;
  color: var(--brand-light);
  font-weight: 700;
  text-decoration: none;
}

.panel {
  padding: 1.1rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1rem;
  background: rgba(15, 23, 42, 0.72);
}

.muted {
  color: #94a3b8;
}

.eyebrow {
  margin: 0 0 0.4rem;
  color: var(--brand-light);
  font-size: 0.8rem;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
}

h1 {
  margin: 0;
  color: #f8fafc;
  font-size: clamp(1.7rem, 6vw, 2.4rem);
  line-height: 1.05;
}

.when {
  margin: 0.5rem 0 1.1rem;
  color: #cbd5e1;
}

.bulk-row {
  display: grid;
  gap: 0.5rem;
  margin-bottom: 1rem;
}

.bulk-button {
  min-height: 52px;
  border: 1px solid rgba(var(--brand-light-rgb), 0.5);
  border-radius: 0.9rem;
  background: rgba(var(--brand-rgb), 0.12);
  color: var(--brand-pale);
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

.bulk-message {
  margin: 0;
  color: var(--ok-light);
  font-size: 0.9rem;
}

.roster {
  display: grid;
  gap: 0.7rem;
  margin: 0;
  padding: 0;
  list-style: none;
}

.player-row {
  display: grid;
  gap: 0.55rem;
  padding: 0.9rem;
  border: 1px solid rgba(148, 163, 184, 0.18);
  border-left-width: 5px;
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.72);
}

.player-row.present { border-left-color: var(--ok); }
.player-row.absent { border-left-color: #ef4444; }
.player-row.excused { border-left-color: #facc15; }

.player-line {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  color: #f8fafc;
  font-size: 1.05rem;
}

.state {
  color: #94a3b8;
  font-size: 0.8rem;
  white-space: nowrap;
}

.state.ok {
  color: var(--ok-light);
}

.status-buttons {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 0.5rem;
}

.status-button {
  min-height: 48px;
  padding: 0 0.4rem;
  border: 1px solid rgba(148, 163, 184, 0.25);
  border-radius: 0.75rem;
  background: rgba(148, 163, 184, 0.08);
  color: #e2e8f0;
  font: inherit;
  font-weight: 700;
  cursor: pointer;
  touch-action: manipulation;
}

.status-button.present.chosen { border-color: var(--ok); background: var(--ok-strong); color: #f0fdf4; }
.status-button.absent.chosen { border-color: #ef4444; background: #dc2626; color: #fef2f2; }
.status-button.excused.chosen { border-color: #facc15; background: #ca8a04; color: #fefce8; }

.status-button:disabled {
  opacity: 0.7;
  cursor: wait;
}

.note-link {
  justify-self: start;
  padding: 0.2rem 0;
  border: 0;
  background: none;
  color: #94a3b8;
  font: inherit;
  font-size: 0.85rem;
  cursor: pointer;
}

.note-input {
  box-sizing: border-box;
  width: 100%;
  padding: 0.65rem 0.8rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 0.7rem;
  background: rgba(15, 23, 42, 0.6);
  color: #f8fafc;
  font: inherit;
}

.row-error {
  margin: 0;
  color: #fca5a5;
  font-size: 0.85rem;
}

.tally {
  position: fixed;
  right: 0;
  bottom: 0;
  left: 0;
  z-index: 20;
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: center;
  gap: 0.4rem 1rem;
  padding: 0.75rem 1rem calc(0.75rem + env(safe-area-inset-bottom));
  border-top: 1px solid rgba(148, 163, 184, 0.2);
  background: rgba(2, 6, 23, 0.96);
  font-weight: 700;
  font-size: 0.9rem;
}

.tally .present { color: var(--ok-light); }
.tally .absent { color: #fca5a5; }
.tally .excused { color: #fde68a; }
.tally .unmarked { color: #94a3b8; }

.done-link {
  padding: 0.55rem 1.1rem;
  border-radius: 0.7rem;
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
  text-decoration: none;
}
</style>
