<script setup lang="ts">
const { isAuthenticated, user, role, logout } = useAuth();
const router = useRouter();

const navigationItems = [
  { label: 'Dashboard', to: '/' },
  { label: 'Academy', to: '/' },
  { label: 'Players', to: '/players' },
  { label: 'Training', to: '/training' },
  { label: 'Matches', to: '/matches' },
];

const userDisplayName = computed(() => {
  if (!user.value?.email) {
    return 'Authenticated user';
  }

  return user.value.email.split('@')[0];
});

async function handleLogout() {
  logout();
  await router.push('/login');
}
</script>

<template>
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
      <span class="user-summary">{{ userDisplayName }} · {{ role || 'Coach' }}</span>
      <button type="button" class="logout-button" @click="handleLogout">Logout</button>
    </div>
  </header>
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
  background: linear-gradient(135deg, #22c55e, #16a34a);
  color: #022c22;
  font-size: 0.8rem;
}

.nav {
  display: flex;
  flex-wrap: wrap;
  gap: 1rem;
}

.nav-link {
  color: #e2e8f0;
  text-decoration: none;
  font-size: 0.95rem;
}

.nav-link:hover {
  color: #86efac;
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
</style>
