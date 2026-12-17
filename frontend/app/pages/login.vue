<script setup lang="ts">
const { login, isAuthenticated } = useAuth();
const router = useRouter();
const route = useRoute();

const email = ref('');
const password = ref('');
const isSubmitting = ref(false);
const errorMessage = ref('');

if (isAuthenticated.value) {
  await navigateTo('/');
}

const redirectTarget = computed(() => {
  const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/';
  return redirect || '/';
});

async function handleSubmit() {
  errorMessage.value = '';

  if (!email.value.trim() || !password.value.trim()) {
    errorMessage.value = 'Email and password are required.';
    return;
  }

  isSubmitting.value = true;

  try {
    await login({
      email: email.value,
      password: password.value,
    });

    await router.push(redirectTarget.value);
  } catch (error: unknown) {
    const message = error && typeof error === 'object' && 'data' in error
      ? (error as { data?: { message?: string } }).data?.message
      : undefined;

    errorMessage.value = message || 'Unable to sign in. Please check your credentials and try again.';
  } finally {
    isSubmitting.value = false;
  }
}
</script>

<template>
  <section class="auth-shell">
    <div class="auth-card">
      <div class="header-block">
        <p class="eyebrow">Welcome back</p>
        <h1>Sign in</h1>
      </div>

      <form class="auth-form" @submit.prevent="handleSubmit">
        <label>
          <span>Email</span>
          <input v-model="email" type="email" autocomplete="email" placeholder="coach@example.com" />
        </label>

        <label>
          <span>Password</span>
          <input v-model="password" type="password" autocomplete="current-password" placeholder="••••••••" />
        </label>

        <p v-if="errorMessage" class="error-message">{{ errorMessage }}</p>

        <button type="submit" :disabled="isSubmitting">
          {{ isSubmitting ? 'Signing in...' : 'Login' }}
        </button>
      </form>

      <p class="switch-link">
        Need an account?
        <NuxtLink to="/register">Create one</NuxtLink>
      </p>
    </div>
  </section>
</template>

<style scoped>
.auth-shell {
  min-height: calc(100vh - 120px);
  display: grid;
  place-items: center;
}

.auth-card {
  width: min(100%, 440px);
  padding: 2rem;
  border: 1px solid rgba(148, 163, 184, 0.2);
  border-radius: 1rem;
  background: rgba(15, 23, 42, 0.82);
  box-shadow: 0 24px 70px rgba(2, 6, 23, 0.45);
}

.header-block {
  margin-bottom: 1.5rem;
}

.eyebrow {
  margin: 0 0 0.5rem;
  color: var(--brand-light);
  font-size: 0.75rem;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
}

h1 {
  margin: 0;
  color: #f8fafc;
  font-size: 2rem;
}

.auth-form {
  display: grid;
  gap: 1rem;
}

.auth-form label {
  display: grid;
  gap: 0.45rem;
  color: #cbd5e1;
  font-weight: 600;
}

.auth-form input {
  padding: 0.8rem 0.9rem;
  border: 1px solid rgba(148, 163, 184, 0.3);
  border-radius: 0.7rem;
  background: rgba(15, 23, 42, 0.9);
  color: #f8fafc;
}

.auth-form input:focus {
  outline: 2px solid rgba(var(--brand-rgb), 0.4);
  border-color: rgba(var(--brand-light-rgb), 0.8);
}

button {
  padding: 0.9rem 1rem;
  border: 0;
  border-radius: 0.8rem;
  background: linear-gradient(135deg, var(--brand), var(--brand-strong));
  color: var(--brand-ink);
  font-size: 1rem;
  font-weight: 700;
  cursor: pointer;
}

button:disabled {
  opacity: 0.7;
  cursor: wait;
}

.error-message {
  margin: 0;
  color: #fca5a5;
  font-size: 0.9rem;
}

.switch-link {
  margin-top: 1.25rem;
  color: #cbd5e1;
  text-align: center;
}

.switch-link a {
  color: var(--brand-light);
  text-decoration: none;
}
</style>
