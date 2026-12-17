<script setup lang="ts">
import type { PlayerMatchStatRecord, PlayerMatchStats } from '~/types/api';
import { deletePlayerMatchStats, describeApiError, fetchPlayerMatchStats, savePlayerMatchStats } from '~/services/apiService';

// Goals, assists and (goalkeepers only) clean sheets per match, on a player's profile.
// Everyone can see them; the player's own coach and administrators can record and change them.
const props = defineProps<{ playerId: string }>();
const emit = defineEmits<{ changed: [] }>();

const MAX_PER_MATCH = 20; // Mirrors PlayerManagementRules.MaxGoalsOrAssistsPerMatch.

const stats = ref<PlayerMatchStats | null>(null);
const loading = ref(true);
const loadError = ref('');

async function load() {
  loading.value = true;
  loadError.value = '';
  try {
    stats.value = await fetchPlayerMatchStats(props.playerId);
  } catch (failure) {
    loadError.value = describeApiError(failure, 'Unable to load match stats.');
  } finally {
    loading.value = false;
  }
}

onMounted(load);
watch(() => props.playerId, load);

// The form: a new record (matchId chosen from the list) or an existing one being edited.
const formOpen = ref(false);
const editingMatch = ref<PlayerMatchStatRecord | null>(null);
const form = reactive({ matchId: '', goals: 0, assists: 0, cleanSheet: false });
const errors = ref<Record<string, string>>({});
const formError = ref('');
const saving = ref(false);
const message = ref('');
const removingId = ref('');

function openNew() {
  editingMatch.value = null;
  Object.assign(form, { matchId: stats.value?.availableMatches[0]?.matchId ?? '', goals: 0, assists: 0, cleanSheet: false });
  errors.value = {};
  formError.value = '';
  message.value = '';
  formOpen.value = true;
}

function openEdit(record: PlayerMatchStatRecord) {
  editingMatch.value = record;
  Object.assign(form, { matchId: record.matchId, goals: record.goals, assists: record.assists, cleanSheet: record.cleanSheet });
  errors.value = {};
  formError.value = '';
  message.value = '';
  formOpen.value = true;
}

function step(field: 'goals' | 'assists', change: number) {
  form[field] = Math.min(MAX_PER_MATCH, Math.max(0, (Number(form[field]) || 0) + change));
}

function validate() {
  const found: Record<string, string> = {};
  if (!form.matchId) found.matchId = 'Choose a match.';
  for (const field of ['goals', 'assists'] as const) {
    const value = Number(form[field]);
    if (!Number.isInteger(value) || value < 0 || value > MAX_PER_MATCH) {
      found[field] = `Enter a whole number from 0 to ${MAX_PER_MATCH}.`;
    }
  }
  errors.value = found;
  return Object.keys(found).length === 0;
}

async function save() {
  formError.value = '';
  if (!stats.value || !validate()) return;

  saving.value = true;
  try {
    await savePlayerMatchStats(props.playerId, form.matchId, {
      goals: Number(form.goals),
      assists: Number(form.assists),
      cleanSheet: stats.value.isGoalkeeper && form.cleanSheet,
    });
    message.value = editingMatch.value ? 'Match stats updated.' : 'Match stats recorded.';
    formOpen.value = false;
    await load();
    emit('changed');
  } catch (failure) {
    const response = failure as { statusCode?: number; data?: { errors?: Record<string, string[]> } } | null;
    const mapped = Object.fromEntries(Object.entries(response?.data?.errors ?? {}).map(([field, list]) => [field, list[0] ?? '']));
    errors.value = mapped;
    if (response?.statusCode === 403) {
      formError.value = 'Only an administrator or this player\'s coach can record match stats.';
    } else if (!Object.keys(mapped).length || mapped.cleanSheet) {
      formError.value = mapped.cleanSheet ?? describeApiError(failure, 'The match stats could not be saved.');
    }
  } finally {
    saving.value = false;
  }
}

async function remove(record: PlayerMatchStatRecord) {
  if (!window.confirm(`Remove the stats for the match against ${record.opponent}?`)) return;
  removingId.value = record.matchId;
  message.value = '';
  try {
    await deletePlayerMatchStats(props.playerId, record.matchId);
    message.value = 'Match stats removed.';
    await load();
    emit('changed');
  } catch (failure) {
    message.value = describeApiError(failure, 'The match stats could not be removed.');
  } finally {
    removingId.value = '';
  }
}

const plural = (count: number, word: string) => `${count} ${word}${count === 1 ? '' : 's'}`;
const formatDate = (value: string) =>
  new Date(value).toLocaleDateString('en-ZA', { day: '2-digit', month: 'short', year: 'numeric' });
const venue = (isHome?: boolean | null) => (isHome === true ? 'Home' : isHome === false ? 'Away' : '');
const matchLabel = (match: { opponent: string; matchDate: string; isHome?: boolean | null }) =>
  [`vs ${match.opponent}`, formatDate(match.matchDate), venue(match.isHome)].filter(Boolean).join(' · ');
</script>

<template>
  <article class="panel stats-card">
    <div class="panel-header">
      <h2>Match stats</h2>
      <button
        v-if="stats?.canEdit && !formOpen && stats.availableMatches.length"
        type="button"
        class="primary-button"
        @click="openNew"
      >
        + Record match stats
      </button>
    </div>

    <p v-if="loading && !stats" class="muted">Loading match stats…</p>
    <p v-else-if="loadError" class="error-box">{{ loadError }}</p>

    <template v-else-if="stats">
      <div class="totals" :class="{ keeper: stats.isGoalkeeper }">
        <div class="total">
          <strong>{{ stats.totals.matches }}</strong>
          <span>Matches</span>
        </div>
        <div class="total">
          <strong>{{ stats.totals.goals }}</strong>
          <span>Goals</span>
        </div>
        <div class="total">
          <strong>{{ stats.totals.assists }}</strong>
          <span>Assists</span>
        </div>
        <div v-if="stats.isGoalkeeper" class="total clean">
          <strong>{{ stats.totals.cleanSheets }}</strong>
          <span>Clean sheets</span>
        </div>
      </div>

      <p v-if="message" class="message" role="status">{{ message }}</p>

      <form v-if="formOpen" class="stats-form" novalidate @submit.prevent="save">
        <h3>{{ editingMatch ? `Edit: ${matchLabel(editingMatch)}` : 'Record match stats' }}</h3>

        <label v-if="!editingMatch" class="wide">
          Match
          <select v-model="form.matchId" :aria-invalid="Boolean(errors.matchId)">
            <option v-for="match in stats.availableMatches" :key="match.matchId" :value="match.matchId">
              {{ matchLabel(match) }}{{ match.result ? ` · ${match.result}` : '' }}
            </option>
          </select>
          <span v-if="errors.matchId" class="field-error">{{ errors.matchId }}</span>
        </label>

        <div class="counters">
          <div v-for="field in (['goals', 'assists'] as const)" :key="field" class="counter">
            <span class="counter-label">{{ field === 'goals' ? 'Goals scored' : 'Assists' }}</span>
            <div class="stepper">
              <button type="button" :aria-label="`One less ${field === 'goals' ? 'goal' : 'assist'}`" @click="step(field, -1)">−</button>
              <input
                v-model.number="form[field]"
                type="number"
                inputmode="numeric"
                min="0"
                :max="MAX_PER_MATCH"
                :aria-label="field === 'goals' ? 'Goals scored' : 'Assists'"
                :aria-invalid="Boolean(errors[field])"
              >
              <button type="button" :aria-label="`One more ${field === 'goals' ? 'goal' : 'assist'}`" @click="step(field, 1)">+</button>
            </div>
            <span v-if="errors[field]" class="field-error">{{ errors[field] }}</span>
          </div>
        </div>

        <label v-if="stats.isGoalkeeper" class="clean-sheet">
          <input v-model="form.cleanSheet" type="checkbox">
          <span><strong>Clean sheet</strong> · the team conceded no goals while this goalkeeper was in goal</span>
        </label>

        <p v-if="formError" class="error-box" role="alert">{{ formError }}</p>

        <div class="form-actions">
          <button type="button" class="secondary-button" :disabled="saving" @click="formOpen = false">Cancel</button>
          <button type="submit" class="primary-button" :disabled="saving">{{ saving ? 'Saving…' : 'Save stats' }}</button>
        </div>
      </form>

      <ul v-if="stats.records.length" class="record-list">
        <li v-for="record in stats.records" :key="record.matchId">
          <div class="record-match">
            <strong>vs {{ record.opponent }}</strong>
            <small>{{ formatDate(record.matchDate) }}{{ venue(record.isHome) ? ` · ${venue(record.isHome)}` : '' }}{{ record.result ? ` · ${record.result}` : '' }}</small>
          </div>
          <div class="record-figures">
            <span class="chip" :class="{ zero: !record.goals }">{{ plural(record.goals, 'goal') }}</span>
            <span class="chip" :class="{ zero: !record.assists }">{{ plural(record.assists, 'assist') }}</span>
            <span v-if="record.cleanSheet" class="chip clean">Clean sheet</span>
          </div>
          <div v-if="record.canEdit" class="record-actions">
            <button type="button" class="link-button" @click="openEdit(record)">Edit</button>
            <button type="button" class="link-button danger" :disabled="removingId === record.matchId" @click="remove(record)">
              {{ removingId === record.matchId ? 'Removing…' : 'Remove' }}
            </button>
          </div>
        </li>
      </ul>

      <p v-else-if="!formOpen" class="muted empty">
        No match stats recorded yet.
        <template v-if="stats.canEdit && !stats.availableMatches.length">
          Stats can be recorded once this player's team has played a match (add matches on the Matches page).
        </template>
      </p>

      <p v-if="!stats.isGoalkeeper && stats.canEdit" class="muted note">
        Clean sheets are only for goalkeepers. Set the position to Goalkeeper with “Edit details” on the Players page to record them.
      </p>
    </template>
  </article>
</template>

<style scoped>
.stats-card {
  margin-bottom: 1.25rem;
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

.totals {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 0.75rem;
  margin-bottom: 1rem;
}

.totals.keeper {
  grid-template-columns: repeat(4, minmax(0, 1fr));
}

.total {
  display: grid;
  justify-items: center;
  gap: 0.2rem;
  padding: 0.85rem 0.5rem;
  border: 1px solid rgba(148, 163, 184, 0.18);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.55);
}

.total strong {
  color: #f8fafc;
  font-family: var(--font-display, inherit);
  font-size: 2rem;
  line-height: 1;
}

.total span {
  color: #94a3b8;
  font-size: 0.82rem;
  text-align: center;
}

.total.clean {
  border-color: rgba(56, 189, 248, 0.45);
  background: rgba(56, 189, 248, 0.08);
}

.total.clean strong {
  color: #7dd3fc;
}

.message {
  margin: 0 0 1rem;
  padding: 0.6rem 0.85rem;
  border-radius: 0.7rem;
  background: rgba(var(--ok-rgb), 0.1);
  color: var(--ok-light);
}

.stats-form {
  display: grid;
  gap: 0.9rem;
  margin-bottom: 1rem;
  padding: 1rem;
  border: 1px solid rgba(var(--brand-light-rgb), 0.3);
  border-radius: 0.9rem;
  background: rgba(var(--brand-rgb), 0.05);
}

.stats-form h3 {
  margin: 0;
  color: #f8fafc;
  font-size: 1rem;
}

label {
  display: grid;
  gap: 0.4rem;
  color: #cbd5e1;
  font-size: 0.9rem;
}

select {
  width: 100%;
  padding: 0.7rem 0.85rem;
  border: 1px solid rgba(148, 163, 184, 0.25);
  border-radius: 0.8rem;
  background: rgba(15, 23, 42, 0.7);
  color: #f8fafc;
  font: inherit;
  color-scheme: dark;
}

.counters {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(170px, 1fr));
  gap: 0.9rem;
}

.counter {
  display: grid;
  gap: 0.4rem;
}

.counter-label {
  color: #cbd5e1;
  font-size: 0.9rem;
}

.stepper {
  display: grid;
  grid-template-columns: 3rem 1fr 3rem;
  overflow: hidden;
  border: 1px solid rgba(148, 163, 184, 0.25);
  border-radius: 0.8rem;
}

.stepper button {
  border: 0;
  background: rgba(148, 163, 184, 0.12);
  color: #f8fafc;
  font-size: 1.4rem;
  cursor: pointer;
}

.stepper button:hover {
  background: rgba(var(--brand-rgb), 0.2);
}

.stepper input {
  width: 100%;
  min-width: 0;
  padding: 0.6rem 0.25rem;
  border: 0;
  background: rgba(15, 23, 42, 0.7);
  color: #f8fafc;
  font: inherit;
  font-size: 1.3rem;
  font-weight: 700;
  text-align: center;
  appearance: textfield;
}

.stepper input::-webkit-outer-spin-button,
.stepper input::-webkit-inner-spin-button {
  margin: 0;
  appearance: none;
}

.stepper:has(input[aria-invalid='true']),
select[aria-invalid='true'] {
  border-color: rgba(248, 113, 113, 0.7);
}

.clean-sheet {
  display: flex;
  align-items: center;
  gap: 0.65rem;
  padding: 0.75rem 0.85rem;
  border: 1px solid rgba(56, 189, 248, 0.35);
  border-radius: 0.8rem;
  background: rgba(56, 189, 248, 0.07);
  cursor: pointer;
}

.clean-sheet input {
  width: 1.25rem;
  height: 1.25rem;
  accent-color: #38bdf8;
}

.clean-sheet strong {
  color: #7dd3fc;
}

.field-error {
  color: #fca5a5;
  font-size: 0.8rem;
}

.error-box {
  margin: 0;
  padding: 0.65rem 0.85rem;
  border-radius: 0.7rem;
  background: rgba(239, 68, 68, 0.08);
  color: #fca5a5;
}

.form-actions {
  display: flex;
  justify-content: flex-end;
  gap: 0.75rem;
}

.primary-button,
.secondary-button {
  padding: 0.65rem 1rem;
  border: 0;
  border-radius: 0.8rem;
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

.primary-button {
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
}

.secondary-button {
  background: rgba(148, 163, 184, 0.12);
  color: #e2e8f0;
}

button:disabled {
  opacity: 0.6;
  cursor: wait;
}

.record-list {
  display: grid;
  gap: 0.6rem;
  margin: 0;
  padding: 0;
  list-style: none;
}

.record-list li {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto auto;
  align-items: center;
  gap: 0.75rem;
  padding: 0.75rem 0.9rem;
  border: 1px solid rgba(148, 163, 184, 0.15);
  border-radius: 0.8rem;
  background: rgba(15, 23, 42, 0.45);
}

.record-match {
  display: grid;
  gap: 0.15rem;
  min-width: 0;
}

.record-match strong {
  overflow: hidden;
  color: #f8fafc;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.record-match small {
  color: #94a3b8;
}

.record-figures {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem;
}

.chip {
  padding: 0.25rem 0.6rem;
  border-radius: 9999px;
  background: rgba(var(--brand-rgb), 0.14);
  color: var(--brand-light);
  font-size: 0.85rem;
  font-weight: 700;
  white-space: nowrap;
}

.chip.zero {
  background: rgba(148, 163, 184, 0.1);
  color: #94a3b8;
}

.chip.clean {
  background: rgba(56, 189, 248, 0.14);
  color: #7dd3fc;
}

.record-actions {
  display: flex;
  gap: 0.25rem;
}

.link-button {
  padding: 0.3rem 0.5rem;
  border: 0;
  background: none;
  color: var(--brand-light);
  font: inherit;
  font-size: 0.88rem;
  cursor: pointer;
}

.link-button.danger {
  color: #fca5a5;
}

.muted {
  color: #94a3b8;
}

.empty {
  margin: 0;
}

.note {
  margin: 0.9rem 0 0;
  font-size: 0.85rem;
}

@media (max-width: 640px) {
  .totals.keeper {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .record-list li {
    grid-template-columns: 1fr;
  }

  .panel-header {
    flex-wrap: wrap;
  }
}
</style>
