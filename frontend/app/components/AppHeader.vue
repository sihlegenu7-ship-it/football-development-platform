<script setup lang="ts">
import { SECTIONS, sectionLabel } from '~/composables/useSection';

const { isAuthenticated, user, role, roles, logout } = useAuth();
const router = useRouter();
const { section } = useSection();
const { current: currentAcademy, academies, content, isAdministrator, selectAcademy } = useAcademy();

const navigationItems = computed(() => [
  { label: 'Dashboard', to: '/' },
  { label: 'Academy', to: '/academy' },
  { label: 'Players', to: '/players' },
  { label: 'Training', to: '/training' },
  { label: 'Matches', to: '/matches' },
  // Only academies with photos in the website have a gallery.
  ...(content.value.gallery?.length ? [{ label: 'Gallery', to: '/gallery' }] : []),
  // Setting up teams, coaches and logins is for administrators only.
  ...(roles.value.includes('Administrator') ? [{ label: 'Teams & Coaches', to: '/teams' }] : []),
]);

const userDisplayName = computed(() => {
  if (!user.value?.email) {
    return 'Authenticated user';
  }

  return user.value.email.split('@')[0];
});

async function handleLogout() {
  await logout();
  await router.push('/login');
}
</script>

<template>
  <div class="header-shell">
  <header class="topbar">
    <div class="brand-block">
      <NuxtLink to="/" class="brand-link">
        <span class="brand-mark">GF</span>
        <span class="brand-text">Grassroots Football</span>
      </NuxtLink>
    </div>

    <nav v-if="isAuthenticated" class="nav" aria-label="Main navigation">
      <NuxtLink
        v-for="item in navigationItems"
        :key="item.label"
        :to="item.to"
        class="nav-link"
      >
        {{ item.label }}
      </NuxtLink>
    </nav>

    <nav v-else class="nav" aria-label="Authentication navigation">
      <NuxtLink to="/login" class="nav-link">Login</NuxtLink>
      <NuxtLink to="/register" class="nav-link">Register</NuxtLink>
    </nav>

    <div v-if="isAuthenticated" class="user-block">
      <!-- The academy being worked in. Administrators switch here; a coach's is fixed. -->
      <div v-if="currentAcademy" class="academy-picker">
        <img v-if="currentAcademy.logoUrl" class="academy-logo" :src="currentAcademy.logoUrl" alt="" width="28" height="28">
        <select
          v-if="isAdministrator && academies.length > 1"
          class="academy-select"
          aria-label="Academy you are working in"
          :value="currentAcademy.id"
          @change="selectAcademy(($event.target as HTMLSelectElement).value)"
        >
          <option v-for="academy in academies" :key="academy.id" :value="academy.id">
            {{ academy.name }}{{ academy.isActive ? '' : ' (inactive)' }}
          </option>
        </select>
        <span v-else class="academy-name">{{ currentAcademy.name }}</span>
      </div>
      <span class="user-summary">{{ userDisplayName }} · {{ role || 'Coach' }}</span>
      <button type="button" class="logout-button" @click="handleLogout">Logout</button>
    </div>
  </header>

  <!-- Section picker: filters Dashboard, Players, Training and Matches to one age group. -->
  <nav v-if="isAuthenticated" class="section-bar" aria-label="Section">
    <span class="section-label">Section</span>
    <div class="section-tabs" role="radiogroup" aria-label="Choose a section">
      <button
        type="button"
        role="radio"
        class="section-tab"
        :class="{ active: !section }"
        :aria-checked="!section"
        @click="section = null"
      >
        All
      </button>
      <button
        v-for="item in SECTIONS"
        :key="item"
        type="button"
        role="radio"
        class="section-tab"
        :class="{ active: section === item }"
        :aria-checked="section === item"
        :title="sectionLabel(item)"
        @click="section = item"
      >
        {{ item }}
      </button>
    </div>
  </nav>
  </div>
</template>

<style scoped>
.topbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  padding: 1rem 2rem;
  border-bottom: 1px solid rgba(148, 163, 184, 0.25);
  background: rgba(15, 23, 42, 0.96);
  color: #f8fafc;
}

.brand-link {
  display: inline-flex;
  align-items: center;
  gap: 0.75rem;
  color: #f8fafc;
  font-weight: 700;
  text-decoration: none;
}

.brand-mark {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 2.25rem;
  height: 2.25rem;
  border-radius: 9999px;
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
  font-size: 0.8rem;
}

.academy-picker {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.25rem 0.5rem 0.25rem 0.3rem;
  border: 1px solid rgba(148, 163, 184, 0.25);
  border-radius: 9999px;
  background: rgba(15, 23, 42, 0.6);
}

.academy-logo {
  width: 1.75rem;
  height: 1.75rem;
  padding: 0.1rem;
  border-radius: 9999px;
  background: #fff;
  object-fit: contain;
}

.academy-name,
.academy-select {
  max-width: 14rem;
  overflow: hidden;
  color: #e2e8f0;
  font-size: 0.85rem;
  font-weight: 600;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.academy-select {
  border: 0;
  background: transparent;
  cursor: pointer;
}

.academy-select option {
  background: #0f172a;
  color: #e2e8f0;
}

.academy-select:focus-visible {
  outline: 2px solid var(--brand-light);
  outline-offset: 2px;
  border-radius: 0.4rem;
}

.nav {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}

/* Menu items are pill buttons, like the section picker; the current page is lit green. */
.nav-link {
  display: inline-flex;
  align-items: center;
  padding: 0.45rem 1rem;
  border: 1px solid rgba(148, 163, 184, 0.3);
  border-radius: 9999px;
  background: rgba(148, 163, 184, 0.08);
  color: #e2e8f0;
  font-size: 0.95rem;
  text-decoration: none;
  white-space: nowrap;
  transition: background-color 0.15s, border-color 0.15s, color 0.15s;
}

.nav-link:hover {
  border-color: rgba(var(--brand-light-rgb), 0.6);
  background: rgba(var(--brand-rgb), 0.12);
  color: #f8fafc;
}

.nav-link:focus-visible,
.section-tab:focus-visible,
.logout-button:focus-visible {
  outline: 2px solid var(--brand-light);
  outline-offset: 2px;
}

.nav-link.router-link-active {
  border-color: rgba(var(--brand-rgb), 0.8);
  background: rgba(var(--brand-rgb), 0.2);
  color: var(--brand-light);
  font-weight: 700;
}

.user-block {
  display: flex;
  align-items: center;
  gap: 0.75rem;
}

.user-summary {
  color: #e2e8f0;
  font-size: 0.85rem;
}

.logout-button {
  border: 1px solid rgba(148, 163, 184, 0.35);
  border-radius: 9999px;
  background: transparent;
  color: #f8fafc;
  padding: 0.5rem 0.8rem;
  cursor: pointer;
}

.logout-button:hover {
  border-color: rgba(248, 113, 113, 0.6);
  background: rgba(239, 68, 68, 0.1);
}

.section-bar {
  display: flex;
  align-items: center;
  gap: 1rem;
  padding: 0.6rem 2rem;
  border-bottom: 1px solid rgba(148, 163, 184, 0.18);
  background: rgba(2, 8, 23, 0.92);
  overflow-x: auto;
  scrollbar-width: none;
}

.section-label {
  flex-shrink: 0;
  color: var(--brand-light);
  font-family: var(--font-display);
  font-size: 0.8rem;
  font-weight: 700;
  letter-spacing: 0.16em;
  text-transform: uppercase;
}

.section-tabs {
  display: flex;
  gap: 0.4rem;
}

.section-tab {
  flex-shrink: 0;
  padding: 0.35rem 0.85rem;
  border: 1px solid rgba(148, 163, 184, 0.25);
  border-radius: 9999px;
  background: transparent;
  color: #cbd5e1;
  font-family: var(--font-display);
  font-size: 1rem;
  font-weight: 700;
  letter-spacing: 0.04em;
  text-transform: uppercase;
  white-space: nowrap;
  cursor: pointer;
}

.section-tab:hover {
  border-color: rgba(var(--brand-light-rgb), 0.6);
  color: #f8fafc;
}

.section-tab.active {
  border-color: transparent;
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
}

/* Narrower screens: the menu gets its own row under the logo and scrolls sideways, like the sections. */
@media (max-width: 1100px) {
  .topbar {
    flex-wrap: wrap;
    row-gap: 0.75rem;
  }

  .nav {
    order: 3;
    flex-wrap: nowrap;
    width: 100%;
    overflow-x: auto;
    scrollbar-width: none;
  }

  .nav-link {
    flex-shrink: 0;
  }
}

@media (max-width: 760px) {
  .topbar {
    padding: 0.85rem 1rem;
  }

  .section-bar {
    padding: 0.6rem 1rem;
  }
}
</style>
