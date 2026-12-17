<script setup lang="ts">
import { describeApiError, fetchPlayerGuardian, savePlayerGuardian } from '~/services/apiService';
import type { PlayerGuardian, PlayerSummary } from '~/types/api';

// A player's parent or guardian and their permission (POPIA consent) to keep the player's details.
// The API only shows these to administrators and the player's own coach.
// optional: the player is in U19 or First team, where a parent or guardian is not required.
const props = defineProps<{ player: PlayerSummary; optional?: boolean }>();
const emit = defineEmits<{ saved: [guardian: PlayerGuardian] }>();

const RELATIONSHIPS = ['Mother', 'Father', 'Grandparent', 'Aunt', 'Uncle', 'Sibling', 'Legal guardian', 'Other'];

const guardian = ref<PlayerGuardian | null>(null);
const loading = ref(false);
const restricted = ref(false);
const loadError = ref('');

async function load() {
  guardian.value = null;
  restricted.value = false;
  loadError.value = '';
  editing.value = false;
  loading.value = true;
  try {
    guardian.value = await fetchPlayerGuardian(props.player.id);
  }
  catch (failure) {
    if ((failure as { statusCode?: number } | null)?.statusCode === 403) {
      restricted.value = true;
    }
    else {
      loadError.value = describeApiError(failure, 'Could not load the parent or guardian details.');
    }
  }
  finally {
    loading.value = false;
  }
}

onMounted(load);
watch(() => props.player.id, load);

const hasDetails = computed(() => Boolean(
  guardian.value?.guardianName || guardian.value?.guardianPhone || guardian.value?.guardianEmail,
));
const consentGiven = computed(() => (guardian.value ? guardian.value.consentGiven : Boolean(props.player.consentGiven)));

function localToday() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
}

function formatDate(value?: string | null) {
  if (!value) return '';
  const date = new Date(`${value}T00:00:00`);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleDateString('en-ZA', { year: 'numeric', month: 'short', day: 'numeric' });
}

// ---- Editing ----
const editing = ref(false);
const saving = ref(false);
const saveError = ref('');
const errors = ref<Record<string, string>>({});
const form = reactive({ name: '', relationship: '', phone: '', email: '', consentGiven: false, consentDate: '' });

function startEdit() {
  const current = guardian.value;
  Object.assign(form, {
    name: current?.guardianName ?? '',
    relationship: current?.guardianRelationship ?? '',
    phone: current?.guardianPhone ?? '',
    email: current?.guardianEmail ?? '',
    consentGiven: current?.consentGiven ?? false,
    consentDate: current?.consentDate ?? '',
  });
  errors.value = {};
  saveError.value = '';
  editing.value = true;
}

// Ticking permission fills in today's date, which can be changed.
watch(() => form.consentGiven, (given) => {
  if (given && !form.consentDate) {
    form.consentDate = localToday();
  }
});

// Mirrors the API's rules so mistakes show before saving.
function validate() {
  const found: Record<string, string> = {};
  const phone = form.phone.trim();
  const email = form.email.trim();
  if (form.name.trim().length > 100) found.name = 'Name cannot be longer than 100 characters.';
  if (phone) {
    const digits = phone.replace(/\D/g, '').length;
    if (phone.length > 30 || digits < 9 || digits > 15 || /[^\d\s+()-]/.test(phone)) {
      found.phone = 'Enter a valid phone number, for example 073 123 4567.';
    }
  }
  if (email && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) found.email = 'Enter a valid email address.';
  if (form.consentGiven) {
    if (!form.name.trim()) found.name = 'Enter the guardian’s name to record their permission.';
    if (!phone && !email) found.phone ??= 'Enter a phone number or email to record their permission.';
    if (!form.consentDate) found.consentDate = 'Enter the date permission was given.';
    else if (form.consentDate > localToday()) found.consentDate = 'The permission date cannot be in the future.';
  }
  errors.value = found;
  return Object.keys(found).length === 0;
}

const FIELD_FROM_API: Record<string, string> = {
  guardianName: 'name', guardianRelationship: 'relationship', guardianPhone: 'phone', guardianEmail: 'email', consentDate: 'consentDate',
};

async function save() {
  saveError.value = '';
  if (!validate()) return;

  saving.value = true;
  try {
    const saved = await savePlayerGuardian(props.player.id, {
      guardianName: form.name.trim() || null,
      guardianRelationship: form.relationship.trim() || null,
      guardianPhone: form.phone.trim() || null,
      guardianEmail: form.email.trim() || null,
      consentGiven: form.consentGiven,
      consentDate: form.consentGiven ? form.consentDate : null,
    });
    guardian.value = saved;
    editing.value = false;
    emit('saved', saved);
  }
  catch (failure) {
    const apiErrors = (failure as { data?: { errors?: Record<string, string[]> } } | null)?.data?.errors ?? {};
    const mapped: Record<string, string> = {};
    for (const [field, messages] of Object.entries(apiErrors)) {
      const key = FIELD_FROM_API[field];
      if (key && messages[0]) mapped[key] = messages[0];
    }
    errors.value = mapped;
    saveError.value = Object.keys(mapped).length ? '' : describeApiError(failure, 'The details could not be saved.');
  }
  finally {
    saving.value = false;
  }
}
</script>

<template>
  <section class="guardian-card" aria-labelledby="guardian-heading">
    <div class="guardian-header">
      <h3 id="guardian-heading">Parent or guardian<span v-if="optional" class="optional-word"> (optional)</span></h3>
      <span v-if="consentGiven" class="consent-tag ok">Permission recorded</span>
      <span v-else-if="optional" class="consent-tag neutral">Not required</span>
      <span v-else class="consent-tag warn">No permission recorded</span>
    </div>

    <p v-if="loading" class="muted">Loading…</p>

    <p v-else-if="restricted" class="muted">
      Only an administrator or this player’s coach can see the parent or guardian’s details.
    </p>

    <p v-else-if="loadError" class="error-box" role="alert">{{ loadError }}</p>

    <form v-else-if="editing" class="guardian-form" novalidate @submit.prevent="save">
      <div class="form-grid">
        <label>
          Name
          <input v-model="form.name" maxlength="100" autocomplete="off" :aria-invalid="Boolean(errors.name)">
          <span v-if="errors.name" class="field-error">{{ errors.name }}</span>
        </label>
        <label>
          Relationship to player
          <select v-model="form.relationship">
            <option value="">Not recorded</option>
            <option v-for="option in RELATIONSHIPS" :key="option" :value="option">{{ option }}</option>
            <option v-if="form.relationship && !RELATIONSHIPS.includes(form.relationship)" :value="form.relationship">{{ form.relationship }}</option>
          </select>
        </label>
        <label>
          Phone
          <input v-model="form.phone" type="tel" placeholder="e.g. 073 123 4567" autocomplete="off" :aria-invalid="Boolean(errors.phone)">
          <span v-if="errors.phone" class="field-error">{{ errors.phone }}</span>
        </label>
        <label>
          Email
          <input v-model="form.email" type="email" placeholder="parent@example.com" autocomplete="off" :aria-invalid="Boolean(errors.email)">
          <span v-if="errors.email" class="field-error">{{ errors.email }}</span>
        </label>
      </div>

      <div class="consent-box">
        <label class="check">
          <input v-model="form.consentGiven" type="checkbox">
          <span>The parent or guardian has given permission for the academy to keep this player’s details.</span>
        </label>
        <label v-if="form.consentGiven" class="date-field">
          Date permission was given
          <input v-model="form.consentDate" type="date" :max="localToday()" :aria-invalid="Boolean(errors.consentDate)">
          <span v-if="errors.consentDate" class="field-error">{{ errors.consentDate }}</span>
        </label>
        <p class="hint">
          Only tick this once they have agreed, for example on a signed registration form. Untick it if they withdraw permission.
        </p>
      </div>

      <p v-if="saveError" class="error-box" role="alert">{{ saveError }}</p>
      <div class="form-actions">
        <button type="button" class="secondary-button" :disabled="saving" @click="editing = false">Cancel</button>
        <button type="submit" class="primary-button" :disabled="saving">{{ saving ? 'Saving…' : 'Save' }}</button>
      </div>
    </form>

    <template v-else>
      <dl v-if="hasDetails" class="guardian-details">
        <div v-if="guardian?.guardianName">
          <dt>Name</dt>
          <dd>{{ guardian.guardianName }}<span v-if="guardian.guardianRelationship" class="muted"> · {{ guardian.guardianRelationship }}</span></dd>
        </div>
        <div v-if="guardian?.guardianPhone">
          <dt>Phone</dt>
          <dd><a :href="`tel:${guardian.guardianPhone.replace(/[^+\d]/g, '')}`">{{ guardian.guardianPhone }}</a></dd>
        </div>
        <div v-if="guardian?.guardianEmail">
          <dt>Email</dt>
          <dd><a :href="`mailto:${guardian.guardianEmail}`">{{ guardian.guardianEmail }}</a></dd>
        </div>
        <div v-if="guardian?.consentGiven">
          <dt>Permission given</dt>
          <dd>{{ formatDate(guardian.consentDate) }}</dd>
        </div>
      </dl>
      <p v-else class="muted">No parent or guardian details yet.</p>

      <p v-if="!consentGiven && !optional" class="warn-note">
        Before keeping a child’s details, the academy needs a parent or guardian’s permission (POPIA).
      </p>

      <button type="button" class="link-button" @click="startEdit">
        {{ hasDetails || guardian?.consentGiven ? 'Edit parent or guardian' : '+ Add parent or guardian' }}
      </button>
    </template>
  </section>
</template>

<style scoped>
.guardian-card {
  display: grid;
  gap: 0.75rem;
  margin-top: 1.25rem;
  padding: 1rem 1.1rem;
  border: 1px solid rgba(148, 163, 184, 0.18);
  border-radius: 0.9rem;
  background: rgba(15, 23, 42, 0.5);
}

.guardian-header {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0.6rem;
}

.guardian-header h3 {
  margin: 0;
  color: #f8fafc;
  font-size: 1.1rem;
}

.consent-tag {
  padding: 0.15rem 0.6rem;
  border-radius: 999px;
  font-family: var(--font-display, inherit);
  font-size: 0.78rem;
  font-weight: 700;
  letter-spacing: 0.04em;
  text-transform: uppercase;
}

.consent-tag.ok {
  background: rgba(var(--ok-rgb), 0.14);
  color: var(--ok-light);
}

.consent-tag.neutral {
  background: rgba(148, 163, 184, 0.14);
  color: #cbd5e1;
}

.optional-word {
  color: #94a3b8;
  font-family: var(--font-body, inherit);
  font-size: 0.9rem;
  font-weight: 500;
}

.consent-tag.warn {
  background: rgba(250, 204, 21, 0.12);
  color: #fde68a;
}

.muted {
  margin: 0;
  color: #94a3b8;
}

.warn-note {
  margin: 0;
  color: #fde68a;
  font-size: 0.88rem;
}

.guardian-details {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  gap: 0.75rem;
  margin: 0;
}

.guardian-details dt {
  color: #94a3b8;
  font-size: 0.8rem;
}

.guardian-details dd {
  margin: 0.2rem 0 0;
  color: #f8fafc;
  overflow-wrap: anywhere;
}

.guardian-details a {
  color: var(--brand-light);
  text-decoration: none;
}

.link-button {
  justify-self: start;
  padding: 0;
  border: 0;
  background: none;
  color: var(--brand-light);
  font: inherit;
  font-weight: 700;
  cursor: pointer;
}

.guardian-form {
  display: grid;
  gap: 0.9rem;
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

input[aria-invalid='true'] {
  border-color: rgba(248, 113, 113, 0.7);
}

.consent-box {
  display: grid;
  gap: 0.7rem;
  padding: 0.9rem;
  border: 1px solid rgba(var(--brand-light-rgb), 0.25);
  border-radius: 0.8rem;
}

.check {
  display: flex;
  align-items: flex-start;
  gap: 0.6rem;
  color: #e2e8f0;
}

.check input {
  width: 1.1rem;
  height: 1.1rem;
  margin-top: 0.15rem;
  padding: 0;
  flex: none;
  accent-color: var(--brand);
}

.date-field {
  max-width: 260px;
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
</style>
