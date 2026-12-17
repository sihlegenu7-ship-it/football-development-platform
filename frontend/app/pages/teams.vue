<script setup lang="ts">
import { SECTIONS, sectionLabel, sectionOf } from '~/composables/useSection';
import {
  assignCoachTeam,
  createCoach,
  createCoachLogin,
  createTeam,
  deactivateTeam,
  describeApiError,
  fetchCoaches,
  fetchTeams,
  updateCoach,
  updateTeam,
} from '~/services/apiService';
import type { CoachSummary, TeamSummary } from '~/types/api';

// Administrators set up the academy's teams, coaches and coach logins here.
const { roles } = useAuth();
const isAdministrator = computed(() => roles.value.includes('Administrator'));

const { data, pending, error, refresh } = await useAsyncData(
  'teams-and-coaches',
  async () => {
    if (!isAdministrator.value) {
      return { teams: [] as TeamSummary[], coaches: [] as CoachSummary[] };
    }
    const [teams, coaches] = await Promise.all([fetchTeams(), fetchCoaches()]);
    return { teams, coaches };
  },
);

const teams = computed(() => data.value?.teams ?? []);
const coaches = computed(() => data.value?.coaches ?? []);
const successMessage = ref('');

function coachName(coach: CoachSummary) {
  return `${coach.firstName} ${coach.lastName}`.trim();
}

// Teams in section order (U9 first, First team last), inactive teams at the end.
const sortedTeams = computed(() => [...teams.value].sort((a, b) => {
  if (a.isActive !== b.isActive) {
    return a.isActive ? -1 : 1;
  }
  const rank = (team: TeamSummary) => {
    const section = sectionOf(team.ageGroup);
    return section ? SECTIONS.indexOf(section) : SECTIONS.length;
  };
  return rank(a) - rank(b) || a.name.localeCompare(b.name);
}));
const activeTeams = computed(() => sortedTeams.value.filter(team => team.isActive));

function sectionName(ageGroup: string) {
  const section = sectionOf(ageGroup);
  return section ? sectionLabel(section) : ageGroup;
}

async function done(message: string) {
  await refresh();
  successMessage.value = message;
}

// ---- Teams ----
const teamForm = reactive({ mode: 'closed' as 'closed' | 'add' | 'edit', id: '', name: '', ageGroup: '', coachId: '', originalCoachId: '' });
const teamErrors = ref<Record<string, string>>({});
const teamSaving = ref(false);
const teamFormError = ref('');

function openTeamForm(team?: TeamSummary) {
  Object.assign(teamForm, {
    mode: team ? 'edit' : 'add',
    id: team?.id ?? '',
    name: team?.name ?? '',
    ageGroup: team ? sectionOf(team.ageGroup) ?? '' : '',
    coachId: team?.coachId ?? '',
    originalCoachId: team?.coachId ?? '',
  });
  teamErrors.value = {};
  teamFormError.value = '';
  successMessage.value = '';
}

async function saveTeam() {
  teamErrors.value = {};
  teamFormError.value = '';
  const name = teamForm.name.trim();
  if (!name) teamErrors.value.name = 'Team name is required.';
  else if (name.length > 200) teamErrors.value.name = 'Team name must be 200 characters or fewer.';
  if (!teamForm.ageGroup) teamErrors.value.ageGroup = 'Choose a section.';
  if (Object.keys(teamErrors.value).length) return;

  teamSaving.value = true;
  try {
    let teamId = teamForm.id;
    if (teamForm.mode === 'add') {
      teamId = (await createTeam({ name, ageGroup: teamForm.ageGroup })).id;
    }
    else {
      await updateTeam(teamId, { name, ageGroup: teamForm.ageGroup });
    }

    if (teamForm.coachId && teamForm.coachId !== teamForm.originalCoachId) {
      try {
        await assignCoachTeam(teamForm.coachId, teamId);
      }
      catch (assignError) {
        teamFormError.value = `The team was saved, but the coach could not be set: ${describeApiError(assignError, 'please try again.')}`;
        await refresh();
        return;
      }
    }

    const verb = teamForm.mode === 'add' ? 'added' : 'updated';
    teamForm.mode = 'closed';
    await done(`Team “${name}” ${verb}.`);
  }
  catch (saveError) {
    teamFormError.value = describeApiError(saveError, 'The team could not be saved.');
  }
  finally {
    teamSaving.value = false;
  }
}

const confirmingTeamId = ref('');
const teamActionError = ref('');

async function confirmDeactivateTeam(team: TeamSummary) {
  teamActionError.value = '';
  try {
    await deactivateTeam(team.id);
    confirmingTeamId.value = '';
    await done(`Team “${team.name}” deactivated.`);
  }
  catch (deactivateError) {
    teamActionError.value = describeApiError(deactivateError, 'The team could not be deactivated.');
  }
}

// ---- Coaches ----
const coachForm = reactive({ mode: 'closed' as 'closed' | 'add' | 'edit', id: '', firstName: '', lastName: '', email: '', phone: '', teamId: '' });
const coachErrors = ref<Record<string, string>>({});
const coachSaving = ref(false);
const coachFormError = ref('');

function openCoachForm(coach?: CoachSummary) {
  Object.assign(coachForm, {
    mode: coach ? 'edit' : 'add',
    id: coach?.id ?? '',
    firstName: coach?.firstName ?? '',
    lastName: coach?.lastName ?? '',
    email: coach?.email ?? '',
    phone: coach?.phone ?? '',
    teamId: '',
  });
  coachErrors.value = {};
  coachFormError.value = '';
  successMessage.value = '';
}

async function saveCoach() {
  coachErrors.value = {};
  coachFormError.value = '';
  const payload = {
    firstName: coachForm.firstName.trim(),
    lastName: coachForm.lastName.trim(),
    email: coachForm.email.trim(),
    phone: coachForm.phone.trim() || null,
  };
  if (!payload.firstName) coachErrors.value.firstName = 'First name is required.';
  if (!payload.lastName) coachErrors.value.lastName = 'Last name is required.';
  if (!payload.email) coachErrors.value.email = 'Email is required.';
  else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(payload.email)) coachErrors.value.email = 'Enter a valid email address.';
  if (Object.keys(coachErrors.value).length) return;

  coachSaving.value = true;
  try {
    const saved = coachForm.mode === 'add'
      ? await createCoach(payload)
      : await updateCoach(coachForm.id, payload);

    if (coachForm.teamId) {
      try {
        await assignCoachTeam(saved.id, coachForm.teamId);
      }
      catch (assignError) {
        coachFormError.value = `The coach was saved, but the team could not be set: ${describeApiError(assignError, 'please try again.')}`;
        await refresh();
        return;
      }
    }

    const verb = coachForm.mode === 'add' ? 'added' : 'updated';
    coachForm.mode = 'closed';
    await done(`Coach ${payload.firstName} ${payload.lastName} ${verb}.${verb === 'added' ? ' Next, create their login so they can sign in.' : ''}`);
  }
  catch (saveError) {
    coachFormError.value = describeApiError(saveError, 'The coach could not be saved.');
  }
  finally {
    coachSaving.value = false;
  }
}

// ---- Coach logins ----
const loginCoachId = ref('');
const loginForm = reactive({ password: '', confirm: '' });
const loginError = ref('');
const loginSaving = ref(false);

function openLoginForm(coach: CoachSummary) {
  loginCoachId.value = coach.id;
  loginForm.password = '';
  loginForm.confirm = '';
  loginError.value = '';
  successMessage.value = '';
}

// Mirrors the API's password rules so the coach hears about them before saving.
function passwordProblem(password: string) {
  if (password.length < 8) return 'Use at least 8 characters.';
  if (!/[A-Z]/.test(password)) return 'Add a capital letter.';
  if (!/[a-z]/.test(password)) return 'Add a small letter.';
  if (!/\d/.test(password)) return 'Add a number.';
  if (!/[^A-Za-z0-9]/.test(password)) return 'Add a symbol, such as ! or #.';
  return '';
}

async function saveLogin(coach: CoachSummary) {
  loginError.value = passwordProblem(loginForm.password)
    || (loginForm.password !== loginForm.confirm ? 'The two passwords do not match.' : '');
  if (loginError.value) return;

  loginSaving.value = true;
  try {
    await createCoachLogin(coach.email, loginForm.password);
    loginCoachId.value = '';
    await done(`${coachName(coach)} can now sign in with ${coach.email} and the password you chose. Share it with them privately.`);
  }
  catch (createError) {
    loginError.value = describeApiError(createError, 'The login could not be created.');
  }
  finally {
    loginSaving.value = false;
    loginForm.password = '';
    loginForm.confirm = '';
  }
}
</script>

<template>
  <div>
    <section class="page-header">
      <div>
        <p class="eyebrow">Academy setup</p>
        <h1>Teams &amp; coaches</h1>
      </div>
      <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
    </section>

    <section v-if="!isAdministrator" class="panel empty-state">
      <p>Only administrators can set up teams and coaches. Ask an administrator if something needs changing.</p>
    </section>

    <section v-else-if="pending && !data" class="panel empty-state">
      <p>Loading teams and coaches…</p>
    </section>

    <section v-else-if="error" class="panel empty-state">
      <p>{{ describeApiError(error, 'Unable to load teams and coaches.') }}</p>
    </section>

    <template v-else>
      <p v-if="successMessage" class="success-box" role="status">{{ successMessage }}</p>

      <!-- Teams -->
      <section class="panel">
        <div class="panel-header">
          <h2>Teams</h2>
          <button v-if="teamForm.mode !== 'add'" type="button" class="primary-link" @click="openTeamForm()">+ Add team</button>
        </div>

        <form v-if="teamForm.mode !== 'closed'" class="inline-form" novalidate @submit.prevent="saveTeam">
          <h3>{{ teamForm.mode === 'add' ? 'Add a team' : `Edit team: ${teamForm.name}` }}</h3>
          <div class="form-grid">
            <label>
              Team name *
              <input v-model="teamForm.name" maxlength="200" placeholder="e.g. Under 13 A" :aria-invalid="Boolean(teamErrors.name)">
              <span v-if="teamErrors.name" class="field-error">{{ teamErrors.name }}</span>
            </label>
            <label>
              Section *
              <select v-model="teamForm.ageGroup" :aria-invalid="Boolean(teamErrors.ageGroup)">
                <option value="" disabled>Choose a section</option>
                <option v-for="section in SECTIONS" :key="section" :value="section">{{ sectionLabel(section) }}</option>
              </select>
              <span v-if="teamErrors.ageGroup" class="field-error">{{ teamErrors.ageGroup }}</span>
            </label>
            <label>
              Coach
              <select v-model="teamForm.coachId">
                <option v-if="!teamForm.originalCoachId" value="">No coach yet</option>
                <option v-for="coach in coaches" :key="coach.id" :value="coach.id">{{ coachName(coach) }}</option>
              </select>
              <span v-if="!coaches.length" class="hint">Add a coach below first, then pick them here.</span>
            </label>
          </div>
          <p v-if="teamFormError" class="error-box" role="alert">{{ teamFormError }}</p>
          <div class="form-actions">
            <button type="button" class="secondary-button" :disabled="teamSaving" @click="teamForm.mode = 'closed'">Cancel</button>
            <button type="submit" class="primary-button" :disabled="teamSaving">{{ teamSaving ? 'Saving…' : 'Save team' }}</button>
          </div>
        </form>

        <p v-if="!sortedTeams.length" class="empty-state">No teams yet. Use “Add team” to create the first one.</p>

        <ul v-else class="row-list">
          <li v-for="team in sortedTeams" :key="team.id" class="row" :class="{ inactive: !team.isActive }">
            <div class="row-main">
              <strong>{{ team.name }}</strong>
              <span class="tag">{{ sectionName(team.ageGroup) }}</span>
              <span v-if="!team.isActive" class="tag tag-muted">Inactive</span>
            </div>
            <div class="row-meta">
              <span>{{ team.coachName ? `Coach: ${team.coachName}` : 'No coach yet' }}</span>
              <span>{{ team.playerCount }} {{ team.playerCount === 1 ? 'player' : 'players' }}</span>
            </div>
            <div v-if="team.isActive" class="row-actions">
              <button type="button" class="link-button" @click="openTeamForm(team)">Edit</button>
              <button type="button" class="danger-link" @click="confirmingTeamId = team.id; teamActionError = ''">Deactivate</button>
            </div>
            <div v-if="confirmingTeamId === team.id" class="confirm-box">
              <p>
                <strong>Deactivate {{ team.name }}?</strong>
                It will no longer appear in team lists. Its players keep their records. This cannot be undone in the app yet.
              </p>
              <p v-if="teamActionError" class="error-box" role="alert">{{ teamActionError }}</p>
              <div class="confirm-actions">
                <button type="button" class="secondary-button" @click="confirmingTeamId = ''">Keep active</button>
                <button type="button" class="danger-button" @click="confirmDeactivateTeam(team)">Deactivate</button>
              </div>
            </div>
          </li>
        </ul>
      </section>

      <!-- Coaches -->
      <section class="panel">
        <div class="panel-header">
          <h2>Coaches</h2>
          <button v-if="coachForm.mode !== 'add'" type="button" class="primary-link" @click="openCoachForm()">+ Add coach</button>
        </div>

        <form v-if="coachForm.mode !== 'closed'" class="inline-form" novalidate @submit.prevent="saveCoach">
          <h3>{{ coachForm.mode === 'add' ? 'Add a coach' : `Edit coach: ${coachForm.firstName} ${coachForm.lastName}` }}</h3>
          <div class="form-grid">
            <label>
              First name *
              <input v-model="coachForm.firstName" maxlength="100" :aria-invalid="Boolean(coachErrors.firstName)">
              <span v-if="coachErrors.firstName" class="field-error">{{ coachErrors.firstName }}</span>
            </label>
            <label>
              Last name *
              <input v-model="coachForm.lastName" maxlength="100" :aria-invalid="Boolean(coachErrors.lastName)">
              <span v-if="coachErrors.lastName" class="field-error">{{ coachErrors.lastName }}</span>
            </label>
            <label>
              Email *
              <input v-model="coachForm.email" type="email" placeholder="coach@example.com" :aria-invalid="Boolean(coachErrors.email)">
              <span v-if="coachErrors.email" class="field-error">{{ coachErrors.email }}</span>
              <span v-else class="hint">They will sign in with this email.</span>
            </label>
            <label>
              Phone
              <input v-model="coachForm.phone" type="tel" placeholder="e.g. 073 123 4567">
            </label>
            <label>
              {{ coachForm.mode === 'add' ? 'Team' : 'Also coach team' }}
              <select v-model="coachForm.teamId">
                <option value="">{{ coachForm.mode === 'add' ? 'No team yet' : 'No change' }}</option>
                <option v-for="team in activeTeams" :key="team.id" :value="team.id">
                  {{ team.name }}{{ team.coachName ? ` (now: ${team.coachName})` : '' }}
                </option>
              </select>
            </label>
          </div>
          <p v-if="coachFormError" class="error-box" role="alert">{{ coachFormError }}</p>
          <div class="form-actions">
            <button type="button" class="secondary-button" :disabled="coachSaving" @click="coachForm.mode = 'closed'">Cancel</button>
            <button type="submit" class="primary-button" :disabled="coachSaving">{{ coachSaving ? 'Saving…' : 'Save coach' }}</button>
          </div>
        </form>

        <p v-if="!coaches.length" class="empty-state">No coaches yet. Use “Add coach” to add the first one.</p>

        <ul v-else class="row-list">
          <li v-for="coach in coaches" :key="coach.id" class="row">
            <div class="row-main">
              <strong>{{ coachName(coach) }}</strong>
              <span class="tag" :class="coach.hasLogin ? 'tag-ok' : 'tag-warn'">{{ coach.hasLogin ? 'Can sign in' : 'No login yet' }}</span>
            </div>
            <div class="row-meta">
              <span>{{ coach.email }}</span>
              <span v-if="coach.phone">☎ {{ coach.phone }}</span>
              <span>{{ coach.teamNames.length ? `Teams: ${coach.teamNames.join(', ')}` : 'No team yet' }}</span>
            </div>
            <div class="row-actions">
              <button type="button" class="link-button" @click="openCoachForm(coach)">Edit</button>
              <button v-if="!coach.hasLogin && loginCoachId !== coach.id" type="button" class="link-button" @click="openLoginForm(coach)">Create login</button>
            </div>

            <form v-if="loginCoachId === coach.id" class="inline-form login-form" novalidate @submit.prevent="saveLogin(coach)">
              <h3>Create a login for {{ coachName(coach) }}</h3>
              <p class="hint">They will sign in with <strong>{{ coach.email }}</strong>. Choose a password and give it to them privately.</p>
              <div class="form-grid">
                <label>
                  Password
                  <input v-model="loginForm.password" type="password" autocomplete="new-password">
                </label>
                <label>
                  Repeat password
                  <input v-model="loginForm.confirm" type="password" autocomplete="new-password">
                </label>
              </div>
              <p class="hint">At least 8 characters, with a capital letter, a small letter, a number and a symbol.</p>
              <p v-if="loginError" class="error-box" role="alert">{{ loginError }}</p>
              <div class="form-actions">
                <button type="button" class="secondary-button" :disabled="loginSaving" @click="loginCoachId = ''">Cancel</button>
                <button type="submit" class="primary-button" :disabled="loginSaving">{{ loginSaving ? 'Creating…' : 'Create login' }}</button>
              </div>
            </form>
          </li>
        </ul>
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
  font-size: clamp(2.2rem, 5vw, 3rem);
}

.panel {
  margin-bottom: 1.25rem;
  padding: 1.25rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1.1rem;
  background: rgba(15, 23, 42, 0.72);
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

.secondary-action,
.primary-link {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  padding: 0.7rem 1rem;
  border: 0;
  border-radius: 0.8rem;
  font: inherit;
  font-weight: 700;
  text-decoration: none;
  cursor: pointer;
}

.secondary-action {
  background: rgba(148, 163, 184, 0.08);
  color: #e2e8f0;
}

.primary-link {
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
}

.success-box {
  margin: 0 0 1.25rem;
  padding: 0.7rem 0.9rem;
  border-radius: 0.7rem;
  background: rgba(var(--ok-rgb), 0.1);
  color: var(--ok-light);
}

.empty-state {
  color: #cbd5e1;
}

.row-list {
  display: grid;
  gap: 0.75rem;
  margin: 0;
  padding: 0;
  list-style: none;
}

.row {
  display: grid;
  gap: 0.5rem;
  padding: 0.9rem 1rem;
  border: 1px solid rgba(148, 163, 184, 0.14);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.5);
}

.row.inactive {
  opacity: 0.6;
}

.row-main {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.6rem;
  color: #f8fafc;
}

.row-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem 1.2rem;
  color: #94a3b8;
  font-size: 0.88rem;
  overflow-wrap: anywhere;
}

.row-actions {
  display: flex;
  gap: 1.2rem;
}

.tag {
  padding: 0.15rem 0.55rem;
  border-radius: 999px;
  background: rgba(var(--brand-light-rgb), 0.12);
  color: var(--brand-light);
  font-family: var(--font-display, inherit);
  font-size: 0.78rem;
  font-weight: 700;
  letter-spacing: 0.04em;
  text-transform: uppercase;
}

.tag-muted {
  background: rgba(148, 163, 184, 0.14);
  color: #cbd5e1;
}

.tag-ok {
  background: rgba(var(--ok-rgb), 0.14);
  color: var(--ok-light);
}

.tag-warn {
  background: rgba(250, 204, 21, 0.12);
  color: #fde68a;
}

.link-button,
.danger-link {
  padding: 0;
  border: 0;
  background: none;
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

.link-button {
  color: var(--brand-light);
}

.danger-link {
  color: #fca5a5;
}

.inline-form {
  display: grid;
  gap: 0.9rem;
  margin-bottom: 1rem;
  padding: 1.1rem;
  border: 1px solid rgba(var(--brand-light-rgb), 0.35);
  border-radius: 1rem;
  background: rgba(15, 23, 42, 0.8);
}

.login-form {
  margin: 0.4rem 0 0;
}

.inline-form h3 {
  margin: 0;
  color: #f8fafc;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
  gap: 0.9rem;
}

label {
  display: grid;
  align-content: start;
  gap: 0.4rem;
  min-width: 0;
  color: #cbd5e1;
  font-size: 0.9rem;
}

input,
select {
  box-sizing: border-box;
  width: 100%;
  min-width: 0;
  padding: 0.7rem 0.85rem;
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

.hint {
  margin: 0;
  color: #94a3b8;
  font-size: 0.8rem;
}

.field-error {
  color: #fca5a5;
  font-size: 0.8rem;
}

.error-box {
  margin: 0;
  padding: 0.7rem 0.9rem;
  border-radius: 0.7rem;
  background: rgba(239, 68, 68, 0.08);
  color: #fca5a5;
}

.form-actions,
.confirm-actions {
  display: flex;
  justify-content: flex-end;
  gap: 0.75rem;
}

.primary-button,
.secondary-button,
.danger-button {
  padding: 0.7rem 1.1rem;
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

.danger-button {
  background: #dc2626;
  color: #fff;
}

.confirm-box {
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

button:disabled {
  opacity: 0.6;
  cursor: wait;
}

@media (max-width: 640px) {
  .page-header {
    flex-direction: column;
    align-items: stretch;
  }
}
</style>
