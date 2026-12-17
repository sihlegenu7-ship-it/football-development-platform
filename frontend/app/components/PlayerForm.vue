<script setup lang="ts">
import type { ApiValidationError, PlayerPosition, PlayerSummary, TeamSummary } from '~/types/api';
import { assignPlayerTeam, createPlayer, describeApiError, updatePlayer } from '~/services/apiService';

// Adds a player, or edits one when `player` is given. Mirrors the API's rules
// (PlayerManagementRules) so most mistakes are caught before saving. The API still validates
// everything; its field errors are shown next to the matching input.
const NAME_MAX_LENGTH = 100;
const FOOT_OPTIONS = ['Left', 'Right', 'Both'] as const;
type Foot = '' | (typeof FOOT_OPTIONS)[number];
const POSITION_OPTIONS: readonly PlayerPosition[] = ['Goalkeeper', 'Defender', 'Midfielder', 'Forward'];

const props = defineProps<{
  teams: TeamSummary[];
  isAdministrator: boolean;
  player?: PlayerSummary | null;
}>();

const emit = defineEmits<{
  saved: [player: PlayerSummary, mode: 'created' | 'updated'];
  cancel: [];
}>();

const isEdit = computed(() => Boolean(props.player));
const activeTeams = computed(() => props.teams.filter(team => team.isActive));

// Editing: the API cannot take a player out of a team, so "no team" is offered only when the
// player has none yet. A current team that is now inactive stays listed so the select shows it.
const currentTeamInactive = computed(() =>
  Boolean(props.player?.teamId) && !activeTeams.value.some(team => team.id === props.player!.teamId));
const canChooseNoTeam = computed(() => !isEdit.value ? props.isAdministrator : !props.player?.teamId);

function initialFoot(value?: string | null): Foot {
  return (FOOT_OPTIONS as readonly string[]).includes(value ?? '') ? value as Foot : '';
}

function initialPosition(value?: string | null): '' | PlayerPosition {
  return (POSITION_OPTIONS as readonly string[]).includes(value ?? '') ? value as PlayerPosition : '';
}

const form = reactive({
  firstName: props.player?.firstName ?? '',
  lastName: props.player?.lastName ?? '',
  preferredFoot: initialFoot(props.player?.preferredFoot),
  position: initialPosition(props.player?.position),
  dateOfBirth: props.player?.dateOfBirth?.slice(0, 10) ?? '',
  teamId: props.player
    ? props.player.teamId ?? ''
    // When adding, a single team on offer (a coach's only team, or the selected section's team)
    // is preselected.
    : activeTeams.value.length === 1 ? activeTeams.value[0]!.id : '',
});

const fieldErrors = ref<Record<string, string>>({});
const formError = ref('');
const isSaving = ref(false);

// Local date as yyyy-mm-dd (toISOString would give yesterday's date just after midnight in SAST).
const now = new Date();
const today = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;

function validate(): Record<string, string> {
  const errors: Record<string, string> = {};

  for (const [field, label] of [['firstName', 'First name'], ['lastName', 'Last name']] as const) {
    const value = form[field].trim();
    if (!value) {
      errors[field] = `${label} is required.`;
    } else if (value.length > NAME_MAX_LENGTH) {
      errors[field] = `${label} cannot be longer than ${NAME_MAX_LENGTH} characters.`;
    }
  }

  if (form.dateOfBirth && form.dateOfBirth > today) {
    errors.dateOfBirth = 'Date of birth cannot be in the future.';
  }

  if (!isEdit.value && !props.isAdministrator && !form.teamId) {
    errors.teamId = 'Choose one of the teams you coach.';
  }

  return errors;
}

async function submit() {
  formError.value = '';
  fieldErrors.value = validate();
  if (Object.keys(fieldErrors.value).length) {
    return;
  }

  const details = {
    firstName: form.firstName.trim(),
    lastName: form.lastName.trim(),
    preferredFoot: form.preferredFoot || null,
    position: form.position || null,
    dateOfBirth: form.dateOfBirth || null,
  };

  isSaving.value = true;
  try {
    if (!props.player) {
      emit('saved', await createPlayer({ ...details, teamId: form.teamId || null }), 'created');
      return;
    }

    // Details and team are separate API calls. Details first; if the team move then fails, the
    // details are already saved and saving again simply repeats them.
    let saved = await updatePlayer(props.player.id, details);
    if (form.teamId && form.teamId !== props.player.teamId) {
      try {
        saved = await assignPlayerTeam(props.player.id, form.teamId);
      } catch (teamFailure: unknown) {
        const status = (teamFailure as { statusCode?: number } | null)?.statusCode;
        formError.value = status === 403
          ? 'Details saved, but you can only move players into a team you coach.'
          : `Details saved, but the team was not changed: ${describeApiError(teamFailure, 'please try again.')}`;
        return;
      }
    }

    emit('saved', saved, 'updated');
  } catch (failure: unknown) {
    const response = failure as { statusCode?: number; data?: ApiValidationError } | null;
    const apiErrors = response?.data?.errors ?? {};

    // Field errors from the API go next to their inputs; anything else goes in the summary box.
    const mapped: Record<string, string> = {};
    for (const [field, messages] of Object.entries(apiErrors)) {
      if (field in form && messages.length) {
        mapped[field] = messages.join(' ');
      }
    }
    fieldErrors.value = mapped;

    if (response?.statusCode === 403) {
      formError.value = isEdit.value
        ? 'You can only edit players in a team you coach.'
        : 'You can only add players to a team you coach.';
    } else if (!Object.keys(mapped).length) {
      formError.value = describeApiError(failure, isEdit.value
        ? 'Unable to save the changes. Please try again.'
        : 'Unable to add the player. Please try again.');
    }
  } finally {
    isSaving.value = false;
  }
}
</script>

<template>
  <form class="player-form" novalidate @submit.prevent="submit">
    <div class="form-header">
      <h2>{{ isEdit ? `Edit player: ${player!.firstName} ${player!.lastName}` : 'Add a player' }}</h2>
      <small>Fields marked * are required.</small>
    </div>

    <div class="form-grid">
      <label>
        <span>First name *</span>
        <input
          v-model="form.firstName"
          type="text"
          autocomplete="off"
          :maxlength="NAME_MAX_LENGTH"
          :aria-invalid="Boolean(fieldErrors.firstName)"
          required
        >
        <small v-if="fieldErrors.firstName" class="field-error">{{ fieldErrors.firstName }}</small>
      </label>

      <label>
        <span>Last name *</span>
        <input
          v-model="form.lastName"
          type="text"
          autocomplete="off"
          :maxlength="NAME_MAX_LENGTH"
          :aria-invalid="Boolean(fieldErrors.lastName)"
          required
        >
        <small v-if="fieldErrors.lastName" class="field-error">{{ fieldErrors.lastName }}</small>
      </label>

      <label>
        <span>Date of birth</span>
        <input v-model="form.dateOfBirth" type="date" :max="today" :aria-invalid="Boolean(fieldErrors.dateOfBirth)">
        <small v-if="fieldErrors.dateOfBirth" class="field-error">{{ fieldErrors.dateOfBirth }}</small>
      </label>

      <label>
        <span>Preferred foot</span>
        <select v-model="form.preferredFoot" :aria-invalid="Boolean(fieldErrors.preferredFoot)">
          <option value="">Not recorded</option>
          <option v-for="foot in FOOT_OPTIONS" :key="foot" :value="foot">{{ foot }}</option>
        </select>
        <small v-if="fieldErrors.preferredFoot" class="field-error">{{ fieldErrors.preferredFoot }}</small>
      </label>

      <label>
        <span>Position</span>
        <select v-model="form.position" :aria-invalid="Boolean(fieldErrors.position)">
          <option value="">Not recorded</option>
          <option v-for="position in POSITION_OPTIONS" :key="position" :value="position">{{ position }}</option>
        </select>
        <small v-if="fieldErrors.position" class="field-error">{{ fieldErrors.position }}</small>
        <small v-else class="hint">Only goalkeepers can be credited with clean sheets.</small>
      </label>

      <label class="wide">
        <span>Team{{ !isEdit && !isAdministrator ? ' *' : '' }}</span>
        <select v-model="form.teamId" :aria-invalid="Boolean(fieldErrors.teamId)">
          <option v-if="canChooseNoTeam" value="">{{ isEdit ? 'No team' : 'No team yet' }}</option>
          <option v-else-if="!isEdit" value="">Select your team</option>
          <option v-if="currentTeamInactive" :value="player!.teamId">{{ player!.teamName }} (inactive team)</option>
          <option v-for="team in activeTeams" :key="team.id" :value="team.id">
            {{ team.name }} · {{ team.ageGroup }}
          </option>
        </select>
        <small v-if="fieldErrors.teamId" class="field-error">{{ fieldErrors.teamId }}</small>
        <small v-else-if="isEdit && player!.teamId" class="hint">Players can be moved to another team but not removed from one.</small>
        <small v-else-if="isAdministrator" class="hint">You can leave this empty and assign a team later.</small>
      </label>
    </div>

    <div v-if="formError" class="error-box" role="alert">{{ formError }}</div>

    <div class="form-actions">
      <button type="button" class="secondary-button" :disabled="isSaving" @click="emit('cancel')">Cancel</button>
      <button type="submit" class="primary-button" :disabled="isSaving">
        {{ isSaving ? 'Saving…' : isEdit ? 'Save changes' : 'Add player' }}
      </button>
    </div>
  </form>
</template>

<style scoped>
.player-form {
  display: grid;
  gap: 1rem;
  margin-bottom: 1.25rem;
  padding: 1.25rem;
  border: 1px solid rgba(var(--brand-light-rgb), 0.35);
  border-radius: 1.1rem;
  background: rgba(15, 23, 42, 0.72);
}

.form-header {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 1rem;
}

.form-header h2 {
  margin: 0;
  color: #f8fafc;
}

.form-header small,
.hint {
  color: #94a3b8;
  font-size: 0.8rem;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
  gap: 1rem;
}

.wide {
  grid-column: 1 / -1;
}

label {
  display: grid;
  gap: 0.45rem;
  color: #cbd5e1;
  font-size: 0.9rem;
}

label {
  min-width: 0;
  align-content: start;
}

input,
select {
  box-sizing: border-box;
  width: 100%;
  min-width: 0;
  padding: 0.75rem 0.9rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 0.8rem;
  background: rgba(15, 23, 42, 0.6);
  color: #f8fafc;
  font: inherit;
  color-scheme: dark;
}

input[aria-invalid='true'],
select[aria-invalid='true'] {
  border-color: rgba(248, 113, 113, 0.7);
}

.field-error {
  color: #fca5a5;
  font-size: 0.8rem;
}

.error-box {
  padding: 0.7rem 0.9rem;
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
  padding: 0.75rem 1.1rem;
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
</style>
