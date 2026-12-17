<script setup lang="ts">
import { createAcademy, describeApiError, fetchAcademy, fetchCoaches, fetchPlayers, fetchTeams, updateAcademy } from '~/services/apiService';

// The academy being worked in (a coach's own, or the one an administrator picked in the header).
// Everyone signed in can see its details; only administrators change them or add academies.
const { academies, isAdministrator, selectAcademy } = useAcademy();

const { data: academy, pending, error, refresh } = await useAsyncData('academy-page', () => fetchAcademy());

// This academy's own photos and colour, if it has any (utils/academyContent.ts).
const content = computed(() => academyContentFor(academy.value));
const accentStyle = computed(() => academyAccentStyle(academy.value));

// The academy totals from the API include deactivated players and teams, so count the active ones here.
const { data: counts } = await useAsyncData('academy-page-counts', async () => {
  const [teams, coaches, players] = await Promise.all([fetchTeams(), fetchCoaches(), fetchPlayers()]);
  return {
    teams: teams.filter(team => team.isActive).length,
    coaches: coaches.length,
    players: players.filter(player => player.isActive).length,
  };
});

const editing = ref(false);
const saving = ref(false);
const saveError = ref('');
const successMessage = ref('');
const errors = ref<Record<string, string>>({});
const form = reactive({ name: '', location: '', contactPhone: '', contactEmail: '', description: '', logoUrl: '', brandColour: '' });

// Mirrors the API's limits and rules (AcademyManagementRules).
const LIMITS = { name: 200, location: 200, contactPhone: 50, contactEmail: 200, description: 1000, logoUrl: 300, brandColour: 7 };
const HEX_COLOUR = /^#[0-9a-f]{6}$/i;

function logoProblem(value: string) {
  if (!value) return '';
  if (value.startsWith('/') && !value.startsWith('//')) return '';
  if (/^https:\/\/[^\s]+$/i.test(value)) return '';
  return 'Use a path on this site (starting with /) or an https:// address.';
}

function startEdit() {
  const current = academy.value;
  if (!current) return;
  Object.assign(form, {
    name: current.name ?? '',
    location: current.location ?? '',
    contactPhone: current.contactPhone ?? '',
    contactEmail: current.contactEmail ?? '',
    description: current.description ?? '',
    logoUrl: current.logoUrl ?? '',
    brandColour: current.brandColour ?? '',
  });
  errors.value = {};
  saveError.value = '';
  successMessage.value = '';
  editing.value = true;
}

function validate() {
  const found: Record<string, string> = {};
  if (!form.name.trim()) found.name = 'Academy name is required.';
  for (const [field, max] of Object.entries(LIMITS)) {
    const value = form[field as keyof typeof form].trim();
    if (value.length > max) found[field] = `Keep this to ${max} characters or fewer.`;
  }
  const email = form.contactEmail.trim();
  if (email && !found.contactEmail && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
    found.contactEmail = 'Enter a valid email address.';
  }
  const logo = logoProblem(form.logoUrl.trim());
  if (logo && !found.logoUrl) found.logoUrl = logo;
  const colour = form.brandColour.trim();
  if (colour && !found.brandColour && !HEX_COLOUR.test(colour)) {
    found.brandColour = 'Use a hex colour such as #6CAADD.';
  }
  errors.value = found;
  return Object.keys(found).length === 0;
}

async function save() {
  saveError.value = '';
  if (!academy.value || !validate()) return;

  saving.value = true;
  try {
    await updateAcademy(academy.value.id, {
      name: form.name.trim(),
      location: form.location.trim() || null,
      contactPhone: form.contactPhone.trim() || null,
      contactEmail: form.contactEmail.trim() || null,
      description: form.description.trim() || null,
      logoUrl: form.logoUrl.trim() || null,
      brandColour: form.brandColour.trim() || null,
    });
    await refresh();
    // The header shows the academy's name and logo too.
    await refreshNuxtData(['current-academy', 'academy-list']);
    editing.value = false;
    successMessage.value = 'Academy details saved. The dashboard shows them straight away.';
  }
  catch (failure) {
    const apiErrors = (failure as { data?: { errors?: Record<string, string[]> } } | null)?.data?.errors ?? {};
    const mapped = Object.fromEntries(Object.entries(apiErrors).map(([field, messages]) => [field, messages[0] ?? '']));
    errors.value = mapped;
    saveError.value = Object.keys(mapped).length ? '' : describeApiError(failure, 'The academy details could not be saved.');
  }
  finally {
    saving.value = false;
  }
}

// Adding another academy to the platform (administrators).
const adding = ref(false);
const addForm = reactive({ name: '', location: '' });
const addError = ref('');
const addSaving = ref(false);
const added = ref<{ id: string; name: string } | null>(null);

async function addAcademy() {
  addError.value = '';
  added.value = null;
  const name = addForm.name.trim();
  if (!name) {
    addError.value = 'Give the academy a name.';
    return;
  }
  addSaving.value = true;
  try {
    const created = await createAcademy({ name, location: addForm.location.trim() || null });
    added.value = { id: created.id, name: created.name };
    Object.assign(addForm, { name: '', location: '' });
    adding.value = false;
    await refreshNuxtData('academy-list');
  }
  catch (failure) {
    const apiErrors = (failure as { data?: { errors?: Record<string, string[]> } } | null)?.data?.errors;
    addError.value = apiErrors?.name?.[0] ?? describeApiError(failure, 'The academy could not be added.');
  }
  finally {
    addSaving.value = false;
  }
}

const telHref = (phone: string) => `tel:${phone.replace(/[^+\d]/g, '')}`;
</script>

<template>
  <div :style="accentStyle">
    <section class="page-header">
      <div class="title-row">
        <img v-if="academy?.logoUrl" class="academy-logo" :src="academy.logoUrl" alt="" width="72" height="72">
        <div>
          <p class="eyebrow">The academy</p>
          <h1>{{ academy?.name ?? 'Academy' }}</h1>
        </div>
      </div>
      <NuxtLink to="/" class="secondary-action">Back to dashboard</NuxtLink>
    </section>

    <figure v-if="content.feature" class="academy-photo">
      <img :src="content.feature.src" :alt="content.feature.alt">
    </figure>

    <p v-if="pending && !academy" class="panel muted">Loading academy details…</p>
    <p v-else-if="error" class="panel muted">{{ describeApiError(error, 'Unable to load the academy details.') }}</p>

    <template v-else-if="academy">
      <p v-if="successMessage" class="success-box" role="status">{{ successMessage }}</p>

      <section class="stats-grid">
        <article class="stat-card">
          <span>Active teams</span>
          <strong>{{ counts?.teams ?? '–' }}</strong>
        </article>
        <article class="stat-card">
          <span>Coaches</span>
          <strong>{{ counts?.coaches ?? '–' }}</strong>
        </article>
        <article class="stat-card">
          <span>Active players</span>
          <strong>{{ counts?.players ?? '–' }}</strong>
        </article>
      </section>

      <section class="panel">
        <div class="panel-header">
          <h2>Details</h2>
          <button v-if="isAdministrator && !editing" type="button" class="primary-link" @click="startEdit">Edit details</button>
        </div>

        <form v-if="editing" class="details-form" novalidate @submit.prevent="save">
          <div class="form-grid">
            <label class="wide">
              Academy name *
              <input v-model="form.name" :maxlength="LIMITS.name" :aria-invalid="Boolean(errors.name)">
              <span v-if="errors.name" class="field-error">{{ errors.name }}</span>
            </label>
            <label>
              Location
              <input v-model="form.location" :maxlength="LIMITS.location" placeholder="e.g. Evaton, Gauteng, South Africa" :aria-invalid="Boolean(errors.location)">
              <span v-if="errors.location" class="field-error">{{ errors.location }}</span>
            </label>
            <label>
              Contact phone
              <input v-model="form.contactPhone" type="tel" :maxlength="LIMITS.contactPhone" placeholder="e.g. 073 123 4567" :aria-invalid="Boolean(errors.contactPhone)">
              <span v-if="errors.contactPhone" class="field-error">{{ errors.contactPhone }}</span>
            </label>
            <label>
              Contact email
              <input v-model="form.contactEmail" type="email" :maxlength="LIMITS.contactEmail" placeholder="academy@example.com" :aria-invalid="Boolean(errors.contactEmail)">
              <span v-if="errors.contactEmail" class="field-error">{{ errors.contactEmail }}</span>
            </label>
            <label>
              Logo address
              <input v-model="form.logoUrl" :maxlength="LIMITS.logoUrl" placeholder="e.g. /images/academies/celta/crest.png" :aria-invalid="Boolean(errors.logoUrl)">
              <span v-if="errors.logoUrl" class="field-error">{{ errors.logoUrl }}</span>
            </label>
            <label>
              Brand colour
              <span class="colour-field">
                <input v-model="form.brandColour" :maxlength="LIMITS.brandColour" placeholder="#6CAADD" :aria-invalid="Boolean(errors.brandColour)">
                <span class="swatch" :style="{ background: HEX_COLOUR.test(form.brandColour.trim()) ? form.brandColour.trim() : 'transparent' }" aria-hidden="true" />
              </span>
              <span v-if="errors.brandColour" class="field-error">{{ errors.brandColour }}</span>
            </label>
            <label class="wide">
              Description
              <textarea v-model="form.description" rows="3" :maxlength="LIMITS.description" :aria-invalid="Boolean(errors.description)" />
              <span v-if="errors.description" class="field-error">{{ errors.description }}</span>
            </label>
          </div>
          <p v-if="saveError" class="error-box" role="alert">{{ saveError }}</p>
          <div class="form-actions">
            <button type="button" class="secondary-button" :disabled="saving" @click="editing = false">Cancel</button>
            <button type="submit" class="primary-button" :disabled="saving">{{ saving ? 'Saving…' : 'Save details' }}</button>
          </div>
        </form>

        <dl v-else class="details">
          <div>
            <dt>Location</dt>
            <dd>{{ academy.location || 'Not recorded' }}</dd>
          </div>
          <div>
            <dt>Contact phone</dt>
            <dd>
              <a v-if="academy.contactPhone" :href="telHref(academy.contactPhone)">{{ academy.contactPhone }}</a>
              <template v-else>Not recorded</template>
            </dd>
          </div>
          <div>
            <dt>Contact email</dt>
            <dd>
              <a v-if="academy.contactEmail" :href="`mailto:${academy.contactEmail}`">{{ academy.contactEmail }}</a>
              <template v-else>Not recorded</template>
            </dd>
          </div>
          <div>
            <dt>Brand colour</dt>
            <dd>
              <span v-if="academy.brandColour" class="colour-value"><span class="swatch" :style="{ background: academy.brandColour }" aria-hidden="true" />{{ academy.brandColour }}</span>
              <template v-else>Platform default</template>
            </dd>
          </div>
          <div class="wide">
            <dt>Description</dt>
            <dd>{{ academy.description || 'Not recorded' }}</dd>
          </div>
        </dl>

        <p v-if="!isAdministrator" class="muted note">Only administrators can change these details.</p>
      </section>

      <section v-if="content.highlights" class="panel highlights">
        <div class="panel-header">
          <h2>{{ content.highlights.title }}</h2>
        </div>
        <p class="muted">{{ content.highlights.intro }}</p>
        <div class="highlight-grid">
          <figure v-for="photo in content.highlights.photos" :key="photo.src">
            <img :src="photo.src" :alt="photo.alt" loading="lazy" :width="photo.width" :height="photo.height">
            <figcaption v-if="photo.caption">{{ photo.caption }}</figcaption>
          </figure>
        </div>
      </section>

      <!-- Every academy on the platform; administrators switch between them and add new ones. -->
      <section v-if="isAdministrator" class="panel all-academies">
        <div class="panel-header">
          <h2>All academies</h2>
          <button v-if="!adding" type="button" class="primary-link" @click="adding = true; added = null">+ Add academy</button>
        </div>

        <p v-if="added" class="success-box" role="status">
          {{ added.name }} was added.
          <button type="button" class="inline-link" @click="selectAcademy(added.id)">Work in it now</button>
        </p>

        <form v-if="adding" class="add-form" novalidate @submit.prevent="addAcademy">
          <label>
            Academy name *
            <input v-model="addForm.name" :maxlength="LIMITS.name" placeholder="e.g. Sebokeng Stars Academy">
          </label>
          <label>
            Location
            <input v-model="addForm.location" :maxlength="LIMITS.location" placeholder="e.g. Sebokeng, Gauteng">
          </label>
          <p v-if="addError" class="error-box" role="alert">{{ addError }}</p>
          <div class="form-actions">
            <button type="button" class="secondary-button" :disabled="addSaving" @click="adding = false; addError = ''">Cancel</button>
            <button type="submit" class="primary-button" :disabled="addSaving">{{ addSaving ? 'Adding…' : 'Add academy' }}</button>
          </div>
        </form>

        <ul class="academy-list">
          <li v-for="item in academies" :key="item.id" :class="{ current: item.id === academy.id }">
            <img v-if="item.logoUrl" class="list-logo" :src="item.logoUrl" alt="" width="32" height="32">
            <span v-else class="list-logo placeholder" aria-hidden="true">{{ item.name.slice(0, 1) }}</span>
            <span class="list-name">
              <strong>{{ item.name }}</strong>
              <small>{{ item.location || 'No location' }} · {{ item.teamCount }} teams · {{ item.playerCount }} players{{ item.isActive ? '' : ' · inactive' }}</small>
            </span>
            <span v-if="item.id === academy.id" class="current-tag">Working in</span>
            <button v-else type="button" class="secondary-button small" @click="selectAcademy(item.id)">Switch</button>
          </li>
        </ul>
      </section>
    </template>
  </div>
</template>

<style scoped>
.academy-photo {
  margin: 0 0 1.5rem;
  overflow: hidden;
  border: 1px solid rgba(var(--academy-rgb), 0.45);
  border-radius: 1rem;
}

.academy-photo img {
  display: block;
  width: 100%;
  height: clamp(180px, 32vw, 340px);
  object-fit: cover;
  object-position: center 45%;
}

.highlights {
  margin-top: 1.5rem;
}

.highlight-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(220px, 340px));
  gap: 1rem;
  margin-top: 1rem;
}

.highlight-grid figure {
  margin: 0;
  overflow: hidden;
  border: 1px solid rgba(var(--academy-rgb), 0.45);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.6);
}

.highlight-grid img {
  display: block;
  width: 100%;
  height: auto;
  aspect-ratio: 3 / 4;
  object-fit: cover;
}

.highlight-grid figcaption {
  padding: 0.6rem 0.85rem;
  color: var(--academy);
  font-family: var(--font-display);
  font-size: 1.05rem;
  font-weight: 700;
  letter-spacing: 0.04em;
  text-transform: uppercase;
}

.title-row {
  display: flex;
  align-items: center;
  gap: 1rem;
}

.academy-logo {
  width: 4.5rem;
  height: 4.5rem;
  padding: 0.25rem;
  border-radius: 1rem;
  background: #fff;
  box-shadow: 0 0 0 3px var(--academy);
  object-fit: contain;
}

.colour-field,
.colour-value {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.colour-field input {
  flex: 1;
}

.swatch {
  display: inline-block;
  flex: none;
  width: 1.5rem;
  height: 1.5rem;
  border: 1px solid rgba(148, 163, 184, 0.4);
  border-radius: 0.4rem;
}

.all-academies .add-form {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
  gap: 0.85rem;
  margin-bottom: 1rem;
}

.all-academies .add-form label {
  display: grid;
  gap: 0.35rem;
  color: #cbd5e1;
  font-weight: 600;
}

.all-academies .add-form input {
  padding: 0.7rem 0.8rem;
  border: 1px solid rgba(148, 163, 184, 0.3);
  border-radius: 0.7rem;
  background: rgba(15, 23, 42, 0.9);
  color: #f8fafc;
  font: inherit;
}

.all-academies .add-form .error-box,
.all-academies .add-form .form-actions {
  grid-column: 1 / -1;
}

.academy-list {
  display: grid;
  gap: 0.6rem;
  margin: 0;
  padding: 0;
  list-style: none;
}

.academy-list li {
  display: flex;
  align-items: center;
  gap: 0.85rem;
  padding: 0.7rem 0.85rem;
  border: 1px solid rgba(148, 163, 184, 0.16);
  border-radius: 0.8rem;
  background: rgba(15, 23, 42, 0.5);
}

.academy-list li.current {
  border-color: rgba(var(--brand-rgb), 0.5);
}

.list-logo {
  flex: none;
  width: 2rem;
  height: 2rem;
  border-radius: 9999px;
  background: #fff;
  object-fit: contain;
}

.list-logo.placeholder {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  background: rgba(148, 163, 184, 0.2);
  color: #e2e8f0;
  font-weight: 700;
}

.list-name {
  display: grid;
  flex: 1;
  min-width: 0;
}

.list-name small {
  color: #94a3b8;
}

.current-tag {
  color: var(--brand-light);
  font-size: 0.8rem;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.06em;
}

.secondary-button.small {
  padding: 0.45rem 0.8rem;
}

.inline-link {
  margin-left: 0.35rem;
  padding: 0;
  border: 0;
  background: none;
  color: inherit;
  font: inherit;
  font-weight: 700;
  text-decoration: underline;
  cursor: pointer;
}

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
  font-size: clamp(2rem, 5vw, 3rem);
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

.stats-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 1rem;
  margin-bottom: 1.25rem;
}

.stat-card {
  display: grid;
  gap: 0.4rem;
  padding: 1rem 1.1rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1rem;
  background: rgba(15, 23, 42, 0.72);
}

.stat-card span {
  color: #94a3b8;
}

.stat-card strong {
  color: #f8fafc;
  font-family: var(--font-display, inherit);
  font-size: 2rem;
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

.details {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
  gap: 1rem;
  margin: 0;
}

.details dt {
  color: #94a3b8;
  font-size: 0.85rem;
}

.details dd {
  margin: 0.25rem 0 0;
  color: #f8fafc;
  overflow-wrap: anywhere;
}

.details a {
  color: var(--brand-light);
  text-decoration: none;
}

.wide {
  grid-column: 1 / -1;
}

.muted {
  color: #94a3b8;
}

.note {
  margin: 1rem 0 0;
  font-size: 0.88rem;
}

.success-box {
  margin: 0 0 1.25rem;
  padding: 0.7rem 0.9rem;
  border-radius: 0.7rem;
  background: rgba(var(--ok-rgb), 0.1);
  color: var(--ok-light);
}

.details-form {
  display: grid;
  gap: 0.9rem;
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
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
textarea {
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

textarea {
  resize: vertical;
}

input[aria-invalid='true'],
textarea[aria-invalid='true'] {
  border-color: rgba(248, 113, 113, 0.7);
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

.form-actions {
  display: flex;
  justify-content: flex-end;
  gap: 0.75rem;
}

.primary-button,
.secondary-button {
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

button:disabled {
  opacity: 0.6;
  cursor: wait;
}

@media (max-width: 640px) {
  .page-header {
    flex-direction: column;
    align-items: stretch;
  }

  .stats-grid {
    gap: 0.6rem;
  }
}
</style>
