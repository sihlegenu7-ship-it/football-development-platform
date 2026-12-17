<script setup lang="ts">
import { guardianOptional } from '~/composables/useSection';
import type { AttendanceStatisticsSummary, PlayerProfileResponse, PlayerSummary, TeamSummary } from '~/types/api';
import {
  deactivatePlayer,
  describeApiError,
  fetchPlayerAttendanceSummary,
  fetchPlayerProfile,
  fetchPlayers,
  fetchTeams,
  reactivatePlayer,
} from '~/services/apiService';

const { roles } = useAuth();
const isAdministrator = computed(() => roles.value.includes('Administrator'));

const { data: playerData, pending, error, refresh: refreshPlayers } = await useAsyncData<PlayerSummary[]>('players-list', () => fetchPlayers());

// Teams for the player form. A failure here only hides the form's team list, not the page.
const { data: teamData } = await useAsyncData<TeamSummary[]>('players-teams', () => fetchTeams().catch(() => []));
const teams = computed(() => teamData.value ?? []);

// The add/edit form: closed, adding a new player, or editing the selected one.
const formMode = ref<'closed' | 'add' | 'edit'>('closed');
const successMessage = ref('');
const actionError = ref('');

async function onPlayerSaved(player: PlayerSummary, mode: 'created' | 'updated') {
  formMode.value = 'closed';
  successMessage.value = mode === 'created'
    ? `${fullName(player)} was added. Next, add their parent or guardian and permission below.`
    : `${fullName(player)} was updated.`;
  if (mode === 'created') {
    // Clear filters so the new player is visible.
    clearFilters();
  }
  await refreshPlayers();
  selectedPlayerId.value = player.id;
  // Team or date of birth may have changed what the profile shows.
  await refreshDetails();
}

function openForm(mode: 'add' | 'edit') {
  successMessage.value = '';
  actionError.value = '';
  confirmingDeactivate.value = false;
  formMode.value = mode;
  if (import.meta.client) {
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }
}

// The dashboard's "+ Add player" links here with ?add=1 to open the form straight away.
const route = useRoute();
if (route.query.add) {
  formMode.value = 'add';
  onMounted(() => navigateTo({ path: route.path }, { replace: true }));
}

// Deactivation asks for confirmation first; it can be undone with Reactivate.
const confirmingDeactivate = ref(false);
const isDeactivating = ref(false);

async function confirmDeactivate() {
  const player = selectedSummary.value;
  if (!player) {
    return;
  }

  isDeactivating.value = true;
  actionError.value = '';
  try {
    await deactivatePlayer(player.id);
    confirmingDeactivate.value = false;
    successMessage.value = `${fullName(player)} was deactivated. Tick “Show inactive” to see them or bring them back.`;
    await refreshPlayers();
  } catch (failure: unknown) {
    const status = (failure as { statusCode?: number } | null)?.statusCode;
    actionError.value = status === 403
      ? 'You can only deactivate players in a team you coach.'
      : describeApiError(failure, 'Unable to deactivate this player. Please try again.');
  } finally {
    isDeactivating.value = false;
  }
}

const isReactivating = ref(false);

async function reactivate() {
  const player = selectedSummary.value;
  if (!player) {
    return;
  }

  isReactivating.value = true;
  actionError.value = '';
  successMessage.value = '';
  try {
    const restored = await reactivatePlayer(player.id);
    successMessage.value = restored.teamId
      ? `${fullName(player)} is active again in ${restored.teamName ?? 'their team'}.`
      : `${fullName(player)} is active again. Their old team is no longer active, so choose a new one with “Edit details”.`;
    await refreshPlayers();
    await refreshDetails();
  } catch (failure: unknown) {
    const status = (failure as { statusCode?: number } | null)?.statusCode;
    actionError.value = status === 403
      ? 'You can only reactivate players from a team you coach.'
      : describeApiError(failure, 'Unable to reactivate this player. Please try again.');
  } finally {
    isReactivating.value = false;
  }
}

const allPlayers = computed(() => playerData.value ?? []);

// The header's section picker: only players in that section's teams (players with no team show
// under "All" only). The add form offers that section's teams; editing can move a player anywhere.
const { section, teamIdsIn, inSection } = useSection();
const sectionTeamIds = computed(() => teamIdsIn(teams.value));
const sectionPlayers = computed(() => allPlayers.value.filter(player => inSection(sectionTeamIds.value, player.teamId)));
const formTeams = computed(() => (formMode.value === 'add'
  ? teams.value.filter(team => inSection(sectionTeamIds.value, team.id))
  : teams.value));

// Switching section clears the team filter, which may name a team outside the new section.
watch(section, () => {
  teamFilter.value = '';
});

// Filters: name search, team, and whether to include deactivated players.
const search = ref('');
const teamFilter = ref('');
const showInactive = ref(false);

const teamOptions = computed(() => {
  const names = sectionPlayers.value.map(player => player.teamName).filter((name): name is string => Boolean(name));
  return [...new Set(names)].sort((a, b) => a.localeCompare(b));
});

const NO_TEAM = '__none__';

const players = computed(() => {
  const term = search.value.trim().toLowerCase();
  return sectionPlayers.value.filter((player) => {
    if (!showInactive.value && !player.isActive) {
      return false;
    }

    if (teamFilter.value === NO_TEAM && player.teamName) {
      return false;
    }

    if (teamFilter.value && teamFilter.value !== NO_TEAM && player.teamName !== teamFilter.value) {
      return false;
    }

    return !term || fullName(player).toLowerCase().includes(term);
  });
});

const inactiveCount = computed(() => sectionPlayers.value.filter(player => !player.isActive).length);

// A parent or guardian is optional for U19 and First team players; everyone else needs permission
// recorded (POPIA). Players with no team yet count as needing it.
const teamAgeGroups = computed(() => new Map(teams.value.map(team => [team.id, team.ageGroup])));
function isGuardianOptional(player: PlayerSummary) {
  return guardianOptional(player.teamId ? teamAgeGroups.value.get(player.teamId) : null);
}
function needsConsent(player: PlayerSummary) {
  return player.isActive && !player.consentGiven && !isGuardianOptional(player);
}
const missingConsentCount = computed(() => sectionPlayers.value.filter(needsConsent).length);

async function onGuardianSaved() {
  successMessage.value = '';
  // Refresh the list so its "No permission" markers and count stay current.
  await refreshPlayers();
}

const selectedPlayerId = ref<string | null>(null);

// Keep a valid selection: the first player in the filtered list when the current one drops out.
watch(players, (list) => {
  if (!list.some(player => player.id === selectedPlayerId.value)) {
    selectedPlayerId.value = list[0]?.id ?? null;
  }
}, { immediate: true });

const selectedSummary = computed(() => allPlayers.value.find(player => player.id === selectedPlayerId.value) ?? null);

// Choosing another player closes an open edit form and any pending deactivate confirmation.
watch(selectedPlayerId, () => {
  if (formMode.value === 'edit') {
    formMode.value = 'closed';
  }
  confirmingDeactivate.value = false;
  actionError.value = '';
});

// Age, attendance, status and progress come from the profile endpoint, loaded for the selected
// player only (one request per selection rather than one per player in the list).
// The attendance summary is loaded too, because the profile's percentage alone cannot tell
// "missed every session" (0%) from "no sessions recorded yet".
type SelectedDetails = { profile: PlayerProfileResponse; attendance: AttendanceStatisticsSummary | null };

const { data: detailsData, pending: profilePending, error: profileError, refresh: refreshDetails } = await useAsyncData<SelectedDetails | null>(
  'players-selected-profile',
  async () => {
    const id = selectedPlayerId.value;
    if (!id) {
      return null;
    }

    const [profile, attendance] = await Promise.all([
      fetchPlayerProfile(id),
      fetchPlayerAttendanceSummary(id).catch(() => null),
    ]);
    return { profile, attendance };
  },
  { watch: [selectedPlayerId] },
);

const profile = computed(() => (detailsData.value?.profile.id === selectedPlayerId.value ? detailsData.value.profile : null));
const attendanceRecords = computed(() => (profile.value ? detailsData.value?.attendance?.totalRecords ?? null : null));

function fullName(player: PlayerSummary) {
  return `${player.firstName} ${player.lastName}`.trim();
}

function ageFrom(dateOfBirth?: string | null): number | null {
  if (!dateOfBirth) {
    return null;
  }

  const born = new Date(dateOfBirth);
  if (Number.isNaN(born.getTime())) {
    return null;
  }

  const today = new Date();
  let age = today.getFullYear() - born.getFullYear();
  const hadBirthday = today.getMonth() > born.getMonth()
    || (today.getMonth() === born.getMonth() && today.getDate() >= born.getDate());
  if (!hadBirthday) {
    age -= 1;
  }

  return age;
}

function formatDate(value?: string | null) {
  if (!value) {
    return 'Not recorded';
  }

  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? value
    : date.toLocaleDateString('en-ZA', { year: 'numeric', month: 'short', day: 'numeric' });
}

function clearFilters() {
  search.value = '';
  teamFilter.value = '';
  showInactive.value = false;
}

const statusClass = (status: string) => status.toLowerCase().replace(/\s+/g, '-');
</script>

<template>
  <div>
    <section class="page-header">
      <div>
        <p class="eyebrow">Player management</p>
        <h1>Player overview</h1>
      </div>
      <div class="header-actions">
        <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
        <button v-if="formMode !== 'add' && !pending && !error" type="button" class="primary-link" @click="openForm('add')">
          + Add player
        </button>
      </div>
    </section>

    <PlayerForm
      v-if="formMode !== 'closed'"
      :key="formMode === 'edit' ? `edit-${selectedSummary?.id}` : 'add'"
      :teams="formTeams"
      :is-administrator="isAdministrator"
      :player="formMode === 'edit' ? selectedSummary : null"
      @saved="onPlayerSaved"
      @cancel="formMode = 'closed'"
    />

    <p v-if="successMessage" class="success-box" role="status">{{ successMessage }}</p>

    <section v-if="pending" class="panel empty-state">
      <p>Loading players…</p>
    </section>

    <section v-else-if="error" class="panel empty-state">
      <p>{{ describeApiError(error, 'Unable to load players.') }}</p>
    </section>

    <section v-else-if="!allPlayers.length" class="panel empty-state">
      <p>No players have been added to the academy yet. Use “Add player” to add the first one.</p>
    </section>

    <section v-else-if="!sectionPlayers.length" class="panel empty-state">
      <p>No players in {{ section }} yet. Use “Add player” to add one, or pick another section above.</p>
    </section>

    <section v-else class="player-layout">
      <aside class="panel">
        <div class="panel-header">
          <h2>Players</h2>
          <span>{{ players.length }} of {{ sectionPlayers.length }}</span>
        </div>

        <p v-if="missingConsentCount" class="consent-summary">
          {{ missingConsentCount }} {{ missingConsentCount === 1 ? 'player has' : 'players have' }} no parent or guardian permission recorded.
        </p>

        <div class="filters">
          <input v-model="search" type="search" placeholder="Search by name" aria-label="Search players by name">
          <select v-model="teamFilter" aria-label="Filter by team">
            <option value="">All teams</option>
            <option v-for="team in teamOptions" :key="team" :value="team">{{ team }}</option>
            <option :value="NO_TEAM">No team</option>
          </select>
          <label v-if="inactiveCount" class="toggle">
            <input v-model="showInactive" type="checkbox">
            <span>Show inactive ({{ inactiveCount }})</span>
          </label>
        </div>

        <div v-if="players.length" class="player-list">
          <button
            v-for="player in players"
            :key="player.id"
            type="button"
            class="player-item"
            :class="{ active: player.id === selectedPlayerId, inactive: !player.isActive }"
            @click="selectedPlayerId = player.id"
          >
            <div>
              <strong>{{ fullName(player) }}</strong>
              <small>
                {{ player.teamName || 'No team' }}
                <span v-if="needsConsent(player)" class="no-consent"> · No permission</span>
              </small>
            </div>
            <span v-if="!player.isActive" class="tag">Inactive</span>
            <span v-else-if="ageFrom(player.dateOfBirth) !== null" class="age">{{ ageFrom(player.dateOfBirth) }} yrs</span>
          </button>
        </div>

        <div v-else class="no-match">
          <p>No players match these filters.</p>
          <button type="button" class="link-button" @click="clearFilters">Clear filters</button>
        </div>
      </aside>

      <article v-if="selectedSummary" class="panel profile-panel">
        <div class="panel-header">
          <h2>{{ fullName(selectedSummary) }}</h2>
          <span v-if="!selectedSummary.isActive" class="status-pill inactive">Inactive</span>
          <span v-else-if="profile" class="status-pill" :class="statusClass(profile.status)">
            {{ profile.status }}
          </span>
        </div>

        <div class="profile-grid">
          <div>
            <label>Team</label>
            <strong>{{ selectedSummary.teamName || 'No team' }}</strong>
          </div>
          <div>
            <label>Age</label>
            <strong>{{ ageFrom(selectedSummary.dateOfBirth) ?? 'Not recorded' }}</strong>
          </div>
          <div>
            <label>Preferred foot</label>
            <strong>{{ selectedSummary.preferredFoot || 'Not recorded' }}</strong>
          </div>
          <div>
            <label>Date of birth</label>
            <strong>{{ formatDate(selectedSummary.dateOfBirth) }}</strong>
          </div>
          <div>
            <label>Added on</label>
            <strong>{{ formatDate(selectedSummary.createdAt) }}</strong>
          </div>
          <div>
            <label>Training attendance</label>
            <strong v-if="profile && attendanceRecords === 0" class="muted">No sessions recorded</strong>
            <strong v-else-if="profile">
              {{ profile.attendancePercentage }}%
              <small v-if="attendanceRecords" class="muted">({{ attendanceRecords }} recorded)</small>
            </strong>
            <strong v-else-if="profilePending" class="muted">Loading…</strong>
            <strong v-else class="muted">Not available</strong>
          </div>
        </div>

        <div v-if="profile" class="progress-card">
          <div class="progress-title-row">
            <span>Development progress</span>
            <strong>{{ profile.progress }}%</strong>
          </div>
          <div class="progress-bar">
            <span :style="{ width: `${Math.min(Math.max(profile.progress, 0), 100)}%` }" />
          </div>
          <p v-if="profile.recentAssessment" class="recent">{{ profile.recentAssessment }}</p>
        </div>
        <p v-else-if="profileError" class="muted">{{ describeApiError(profileError, 'Could not load development details.') }}</p>

        <GuardianCard :player="selectedSummary" :optional="isGuardianOptional(selectedSummary)" @saved="onGuardianSaved" />

        <div class="profile-actions">
          <NuxtLink :to="`/players/${selectedSummary.id}`" class="primary-link">View full profile</NuxtLink>
          <template v-if="selectedSummary.isActive && !confirmingDeactivate">
            <button type="button" class="secondary-action" :disabled="formMode === 'edit'" @click="openForm('edit')">
              Edit details
            </button>
            <button type="button" class="danger-link" @click="confirmingDeactivate = true; actionError = ''">
              Deactivate
            </button>
          </template>
        </div>

        <div v-if="confirmingDeactivate" class="confirm-box" role="alertdialog" aria-labelledby="deactivate-title">
          <p id="deactivate-title">
            <strong>Deactivate {{ fullName(selectedSummary) }}?</strong>
            They will be hidden from the player list and can no longer be moved to a team.
            Their history is kept, and you can bring them back later with “Reactivate”.
          </p>
          <div class="confirm-actions">
            <button type="button" class="secondary-action" :disabled="isDeactivating" @click="confirmingDeactivate = false">
              Keep active
            </button>
            <button type="button" class="danger-button" :disabled="isDeactivating" @click="confirmDeactivate">
              {{ isDeactivating ? 'Deactivating…' : 'Yes, deactivate' }}
            </button>
          </div>
        </div>

        <div v-if="!selectedSummary.isActive" class="inactive-note">
          <p class="muted">This player is deactivated. Their history is kept.</p>
          <button type="button" class="primary-link" :disabled="isReactivating" @click="reactivate">
            {{ isReactivating ? 'Reactivating…' : 'Reactivate' }}
          </button>
        </div>
        <div v-if="actionError" class="error-box" role="alert">{{ actionError }}</div>
      </article>
    </section>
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
  border: 0;
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

.header-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
}

.consent-summary {
  margin: -0.4rem 0 0.9rem;
  color: #fde68a;
  font-size: 0.85rem;
}

.no-consent {
  color: #fde68a;
}

.success-box {
  margin: 0 0 1.25rem;
  padding: 0.7rem 0.9rem;
  border-radius: 0.7rem;
  background: rgba(var(--ok-rgb), 0.1);
  color: var(--ok-light);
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
  border-color: rgba(var(--brand-light-rgb), 0.8);
  background: rgba(var(--brand-rgb), 0.1);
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
  background: linear-gradient(90deg, var(--brand-strong), var(--brand));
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
  background: rgba(var(--ok-rgb), 0.14);
  color: var(--ok-light);
}

.status-pill.improving {
  background: rgba(59, 130, 246, 0.14);
  color: #93c5fd;
}

.status-pill.focus-area {
  background: rgba(251, 191, 36, 0.15);
  color: #fcd34d;
}

.status-pill.inactive,
.tag {
  background: rgba(148, 163, 184, 0.15);
  color: #cbd5e1;
}

.tag {
  padding: 0.2rem 0.55rem;
  border-radius: 9999px;
  font-size: 0.7rem;
  font-weight: 700;
}

.player-item.inactive strong {
  color: #94a3b8;
}

.player-item .age {
  color: #cbd5e1;
  font-size: 0.85rem;
}

.filters {
  display: grid;
  gap: 0.6rem;
  margin-bottom: 1rem;
}

.filters input[type='search'],
.filters select {
  box-sizing: border-box;
  width: 100%;
  padding: 0.65rem 0.8rem;
  border: 1px solid rgba(148, 163, 184, 0.25);
  border-radius: 0.7rem;
  background: rgba(15, 23, 42, 0.8);
  color: #e2e8f0;
  font: inherit;
}

.toggle {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  color: #cbd5e1;
  font-size: 0.9rem;
  cursor: pointer;
}

.empty-state,
.no-match {
  color: #cbd5e1;
}

.no-match p {
  margin: 0 0 0.5rem;
}

.link-button {
  padding: 0;
  border: none;
  background: none;
  color: var(--brand-light);
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

.muted {
  color: #94a3b8;
}

.recent {
  margin: 0.85rem 0 0;
  color: #cbd5e1;
  font-size: 0.9rem;
}

.profile-actions {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem;
  margin-top: 1.5rem;
}

button.secondary-action {
  border: 0;
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

button:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.danger-link {
  margin-left: auto;
  padding: 0.8rem 0.5rem;
  border: 0;
  background: none;
  color: #fca5a5;
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

.confirm-box {
  margin-top: 1rem;
  padding: 1rem;
  border: 1px solid rgba(248, 113, 113, 0.4);
  border-radius: 0.9rem;
  background: rgba(239, 68, 68, 0.08);
  color: #fecaca;
}

.confirm-box p {
  margin: 0 0 0.9rem;
  line-height: 1.5;
}

.confirm-box strong {
  display: block;
  margin-bottom: 0.3rem;
  color: #fee2e2;
}

.confirm-actions {
  display: flex;
  justify-content: flex-end;
  gap: 0.75rem;
}

.danger-button {
  padding: 0.8rem 1rem;
  border: 0;
  border-radius: 0.8rem;
  background: #dc2626;
  color: #fff;
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

.inactive-note {
  margin: 1rem 0 0;
}

.error-box {
  margin-top: 1rem;
  padding: 0.7rem 0.9rem;
  border-radius: 0.7rem;
  background: rgba(239, 68, 68, 0.08);
  color: #fca5a5;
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
