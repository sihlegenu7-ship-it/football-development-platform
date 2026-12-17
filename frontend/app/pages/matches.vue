<script setup lang="ts">
import { createMatch, deleteMatch, describeApiError, fetchMatches, fetchPlayers, fetchTeams, updateMatch } from '~/services/apiService';
import type { MatchSummary, PlayerSummary, TeamSummary } from '~/types/api';

// Date and time inputs work in the browser's local time.
const pad = (value: number) => String(value).padStart(2, '0');
const toDateInput = (date: Date) => `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
const toTimeInput = (date: Date) => `${pad(date.getHours())}:${pad(date.getMinutes())}`;
const formatKickOff = (value: string) => new Date(value).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
const homeAwayLabel = (isHome?: boolean | null) => (isHome === true ? 'Home' : isHome === false ? 'Away' : '—');

const { data: matches, pending, error, refresh } = await useAsyncData('matches', () => fetchMatches());
const { data: teams, pending: teamsPending, error: teamsError } = await useAsyncData('match-teams', () => fetchTeams());
const { data: players, pending: playersPending, error: playersError } = await useAsyncData('match-players', () => fetchPlayers());

const isSaving = ref(false);
const saveError = ref<string | null>(null);
const isDeleting = ref<string | null>(null);
const listError = ref<string | null>(null);
const showForm = ref(false);

const form = reactive({
  id: '',
  teamId: '',
  opponent: '',
  homeAway: '' as '' | 'home' | 'away',
  matchDate: toDateInput(new Date()),
  kickOff: '15:00',
  competition: 'League',
  venue: '',
  result: '',
  notes: '',
});

// The header's section picker narrows matches, stats and the team list to one age group.
const { section, teamIdsIn, inSection } = useSection();
const sectionTeamIds = computed(() => teamIdsIn(teams.value));

// Coaches can only add and change matches for the teams they coach; the API enforces this too.
const manageableTeamIds = computed(() => new Set((teams.value ?? []).filter((team) => team.canManage).map((team) => team.id)));
const canManageMatch = (match: MatchSummary) => manageableTeamIds.value.has(match.teamId);
const teamOptions = computed<TeamSummary[]>(() =>
  (teams.value ?? []).filter((team) => team.canManage && inSection(sectionTeamIds.value, team.id)));
const playerOptions = computed<PlayerSummary[]>(() => players.value ?? []);
const teamNameLookup = computed<Record<string, string>>(() => Object.fromEntries((teams.value ?? []).map((team) => [team.id, team.name])));

const matchesList = computed(() => (matches.value ?? []).filter((match) => inSection(sectionTeamIds.value, match.teamId)));
const summaryCards = computed(() => {
  const safeMatches = matchesList.value;

  return [
    { label: 'Total matches', value: String(safeMatches.length), note: 'Recorded fixtures' },
    { label: 'Upcoming', value: String(safeMatches.filter((match) => new Date(match.matchDate) >= new Date()).length), note: 'Future fixtures' },
    { label: 'Results logged', value: String(safeMatches.filter((match) => Boolean(match.result && match.result.trim())).length), note: 'Completed fixtures' },
    { label: 'Teams with fixtures', value: String(new Set(safeMatches.map((match) => match.teamId)).size), note: 'Our squads' },
  ];
});

const upcomingFixtures = computed(() => matchesList.value.filter((match) => new Date(match.matchDate) >= new Date()).slice(0, 4));
const recentResults = computed(() => matchesList.value.filter((match) => Boolean(match.result && match.result.trim())).slice(0, 4));
const selectedTeamPlayers = computed(() => {
  if (!form.teamId) {
    return [];
  }

  return playerOptions.value.filter((player) => player.teamId === form.teamId);
});

const resetForm = () => {
  form.id = '';
  form.teamId = '';
  form.opponent = '';
  form.homeAway = '';
  form.matchDate = toDateInput(new Date());
  form.kickOff = '15:00';
  form.competition = 'League';
  form.venue = '';
  form.result = '';
  form.notes = '';
  showForm.value = false;
  saveError.value = null;
};

const startCreate = () => {
  resetForm();
  showForm.value = true;
};

const startEdit = (match: MatchSummary) => {
  const kickOff = new Date(match.matchDate);
  form.id = match.id;
  form.teamId = match.teamId;
  form.opponent = match.opponent;
  form.homeAway = match.isHome === true ? 'home' : match.isHome === false ? 'away' : '';
  form.matchDate = toDateInput(kickOff);
  form.kickOff = toTimeInput(kickOff);
  form.competition = match.competition;
  form.venue = match.venue ?? '';
  form.result = match.result ?? '';
  form.notes = match.notes ?? '';
  showForm.value = true;
  saveError.value = null;
};

const submitMatch = async () => {
  if (!form.teamId || !form.opponent.trim() || !form.competition.trim() || !form.matchDate || !form.kickOff) {
    saveError.value = 'Choose one of our teams and enter the opposing club, competition, match date and kick-off time.';
    return;
  }

  isSaving.value = true;
  saveError.value = null;

  try {
    const payload = {
      teamId: form.teamId,
      opponent: form.opponent.trim(),
      isHome: form.homeAway === 'home' ? true : form.homeAway === 'away' ? false : null,
      matchDate: new Date(`${form.matchDate}T${form.kickOff}`).toISOString(),
      competition: form.competition.trim(),
      venue: form.venue.trim() || null,
      result: form.result.trim() || null,
      notes: form.notes.trim() || null,
    };

    if (form.id) {
      await updateMatch(form.id, payload);
    } else {
      await createMatch(payload);
    }

    await refresh();
    resetForm();
  } catch (error) {
    saveError.value = describeApiError(error, 'Unable to save the match.');
  } finally {
    isSaving.value = false;
  }
};

const removeMatch = async (matchId: string) => {
  if (!window.confirm('Delete this match record? This will also remove its persisted player statistics.')) {
    return;
  }

  isDeleting.value = matchId;
  listError.value = null;

  try {
    await deleteMatch(matchId);
    await refresh();
  } catch (failure) {
    listError.value = describeApiError(failure, 'Unable to delete the match.');
  } finally {
    isDeleting.value = null;
  }
};
</script>

<template>
  <section class="page-header">
    <div>
      <p class="eyebrow">Match management</p>
      <h1>Match overview</h1>
    </div>
    <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
  </section>

  <div v-if="pending || teamsPending || playersPending" class="loading">Loading match data...</div>
  <div v-else-if="error || teamsError || playersError" class="error">Unable to load match data from the real API.</div>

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
        <h2>Match records</h2>
        <button v-if="manageableTeamIds.size" type="button" class="link-button" @click="startCreate()">
          {{ showForm ? 'Close' : 'Add match' }}
        </button>
        <small v-else class="muted-note">Only administrators and a team's coach can add matches.</small>
      </div>

      <form v-if="showForm" class="match-form" @submit.prevent="submitMatch">
        <div class="form-grid">
          <label>
            Our team
            <select v-model="form.teamId">
              <option value="">Select a team</option>
              <option v-for="team in teamOptions" :key="team.id" :value="team.id">
                {{ team.name }} · {{ team.ageGroup }}
              </option>
            </select>
          </label>
          <label>
            Opposing club
            <input v-model="form.opponent" type="text" maxlength="200" placeholder="e.g. Riverside United" />
            <small class="field-hint">Type the club's name. External clubs do not need an account or a team on this platform.</small>
          </label>
          <label>
            Home or away
            <select v-model="form.homeAway">
              <option value="">Not set</option>
              <option value="home">Home</option>
              <option value="away">Away</option>
            </select>
          </label>
          <label>
            Match date
            <input v-model="form.matchDate" type="date" />
          </label>
          <label>
            Kick-off time
            <input v-model="form.kickOff" type="time" />
          </label>
          <label>
            Competition
            <input v-model="form.competition" type="text" maxlength="100" placeholder="League" />
          </label>
          <label>
            Venue
            <input v-model="form.venue" type="text" maxlength="200" placeholder="Home Ground" />
          </label>
          <label>
            Result
            <input v-model="form.result" type="text" maxlength="50" placeholder="3-1 Win" />
          </label>
        </div>

        <label>
          Notes
          <textarea v-model="form.notes" rows="3" maxlength="1000" placeholder="Match notes or context"></textarea>
        </label>

        <div v-if="selectedTeamPlayers.length" class="player-list-box">
          <strong>Players available for this team</strong>
          <ul>
            <li v-for="player in selectedTeamPlayers" :key="player.id">
              {{ player.firstName }} {{ player.lastName }}
            </li>
          </ul>
        </div>

        <div v-if="saveError" class="error-box">{{ saveError }}</div>

        <div class="form-actions">
          <button type="submit" class="primary-button" :disabled="isSaving">
            {{ isSaving ? 'Saving...' : form.id ? 'Update match' : 'Save match' }}
          </button>
        </div>
      </form>
    </section>

    <section class="content-grid">
      <article class="panel">
        <div class="panel-header">
          <h2>Upcoming fixtures</h2>
        </div>

        <div v-if="upcomingFixtures.length" class="fixture-list">
          <div v-for="fixture in upcomingFixtures" :key="fixture.id" class="fixture-card">
            <div class="fixture-head">
              <div>
                <strong>{{ teamNameLookup[fixture.teamId] || fixture.teamName }}</strong>
                <span>{{ fixture.opponent }}</span>
              </div>
              <span class="chip scheduled">{{ fixture.result || 'Scheduled' }}</span>
            </div>

            <div class="fixture-meta">
              <span>{{ formatKickOff(fixture.matchDate) }}</span>
              <span>{{ homeAwayLabel(fixture.isHome) }} · {{ fixture.venue || 'Venue TBD' }}</span>
              <span>{{ fixture.competition }}</span>
            </div>
          </div>
        </div>

        <div v-else class="empty-state">No upcoming fixtures are scheduled.</div>
      </article>

      <article class="panel">
        <div class="panel-header">
          <h2>Recent results</h2>
        </div>

        <ul v-if="recentResults.length" class="result-list">
          <li v-for="result in recentResults" :key="result.id">
            <div>
              <strong>{{ teamNameLookup[result.teamId] || result.teamName }}</strong>
              <small>{{ result.opponent }}</small>
            </div>
            <div class="result-score">
              <span>{{ result.result || 'Pending' }}</span>
              <small>{{ result.competition }}</small>
            </div>
          </li>
        </ul>

        <div v-else class="empty-state">{{ section ? `No match results for ${section} yet.` : 'No match results have been logged yet.' }}</div>
      </article>
    </section>

    <section class="panel table-panel">
      <div class="panel-header">
        <h2>Match history</h2>
      </div>

      <div v-if="listError" class="error-box" role="alert">{{ listError }}</div>

      <div v-if="matchesList.length" class="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Team</th>
              <th>Opponent</th>
              <th>H/A</th>
              <th>Kick-off</th>
              <th>Competition</th>
              <th>Venue</th>
              <th>Result</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="match in matchesList" :key="match.id">
              <td>{{ teamNameLookup[match.teamId] || match.teamName }}</td>
              <td>{{ match.opponent }}</td>
              <td>{{ homeAwayLabel(match.isHome) }}</td>
              <td>{{ formatKickOff(match.matchDate) }}</td>
              <td>{{ match.competition }}</td>
              <td>{{ match.venue || '—' }}</td>
              <td>{{ match.result || 'Pending' }}</td>
              <td class="action-cell">
                <template v-if="canManageMatch(match)">
                  <button type="button" class="mini-button" @click="startEdit(match)">Edit</button>
                  <button type="button" class="mini-button danger" :disabled="isDeleting === match.id" @click="removeMatch(match.id)">
                    {{ isDeleting === match.id ? 'Deleting...' : 'Delete' }}
                  </button>
                </template>
                <span v-else class="muted-note">View only</span>
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <div v-else class="empty-state">{{ section ? `No matches for ${section} yet.` : 'No match records exist yet.' }}</div>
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

.mini-button.danger {
  background: rgba(239, 68, 68, 0.12);
  color: #fca5a5;
}

.stats-grid,
.content-grid {
  display: grid;
  gap: 1.25rem;
}

.stats-grid {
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

.content-grid {
  grid-template-columns: 1.3fr 0.9fr;
  margin-bottom: 1.5rem;
}

.panel {
  padding: 1.25rem;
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

.create-panel {
  margin-bottom: 1.5rem;
}

.match-form {
  display: grid;
  gap: 1rem;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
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

.form-actions {
  display: flex;
  justify-content: flex-end;
}

.field-hint {
  color: #94a3b8;
  font-size: 0.8rem;
}

.muted-note {
  color: #94a3b8;
  font-size: 0.85rem;
}

.error-box {
  padding: 0.7rem 0.9rem;
  border-radius: 0.7rem;
  background: rgba(239, 68, 68, 0.08);
  color: #fca5a5;
}

.player-list-box {
  display: grid;
  gap: 0.5rem;
  margin-top: 0.5rem;
  padding: 0.75rem 1rem;
  border: 1px solid rgba(148, 163, 184, 0.18);
  border-radius: 0.8rem;
  background: rgba(15, 23, 42, 0.55);
}

.player-list-box strong {
  color: #f8fafc;
}

.player-list-box ul {
  list-style: none;
  padding: 0;
  margin: 0;
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}

.player-list-box li {
  border-radius: 999px;
  padding: 0.35rem 0.7rem;
  background: rgba(var(--brand-rgb), 0.1);
  color: var(--brand-pale);
}

.fixture-list,
.result-list {
  display: grid;
  gap: 0.9rem;
}

.fixture-card,
.result-list li {
  display: grid;
  gap: 0.55rem;
  padding: 1rem;
  border: 1px solid rgba(148, 163, 184, 0.16);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.55);
}

.fixture-head,
.fixture-meta,
.result-score {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 0.75rem;
}

.fixture-head strong,
.result-list strong {
  color: #f8fafc;
}

.fixture-head span,
.fixture-meta span,
.result-list small,
.result-score small,
.empty-state,
.loading,
.error {
  color: #cbd5e1;
}

.chip {
  padding: 0.35rem 0.6rem;
  border-radius: 999px;
  background: rgba(var(--brand-light-rgb), 0.15);
  color: var(--brand-light);
  font-size: 0.75rem;
}

.chip.scheduled {
  background: rgba(59, 130, 246, 0.15);
  color: #93c5fd;
}

.table-wrap {
  overflow-x: auto;
}

table {
  width: 100%;
  border-collapse: collapse;
  color: #e2e8f0;
}

th,
td {
  padding: 0.9rem 0.75rem;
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

.action-cell {
  display: flex;
  gap: 0.5rem;
  flex-wrap: wrap;
}

.empty-state,
.loading,
.error {
  padding: 1rem 0;
}
</style>
