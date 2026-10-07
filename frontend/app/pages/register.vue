<script setup lang="ts">
const { register, isAuthenticated } = useAuth();
const router = useRouter();

const email = ref('');
const password = ref('');
const role = ref('Coach');
const isSubmitting = ref(false);
const errorMessage = ref('');
const successMessage = ref('');

if (isAuthenticated.value) {
  await navigateTo('/');
}

async function handleSubmit() {
  errorMessage.value = '';
  successMessage.value = '';

  if (!email.value.trim() || !password.value.trim()) {
    errorMessage.value = 'Email and password are required.';
    return;
  }

  if (password.value.length < 8) {
    errorMessage.value = 'Password must be at least 8 characters long.';
    return;
  }

  isSubmitting.value = true;

  try {
    await register({
      email: email.value,
      password: password.value,
      role: role.value,
    });

    successMessage.value = 'Registration successful. Redirecting to login...';
    await new Promise((resolve) => setTimeout(resolve, 500));
    await router.push('/login');
  } catch (error: unknown) {
    const message = error && typeof error === 'object' && 'data' in error
      ? (error as { data?: { message?: string } }).data?.message
      : undefined;

    errorMessage.value = message || 'Unable to complete registration.';
  } finally {
    isSubmitting.value = false;
  }
}
</script>

<template>
  <section class="auth-shell">
    <div class="auth-card">
      <div class="header-block">
        <p class="eyebrow">Create account</p>
        <h1>Register</h1>
      </div>

      <form class="auth-form" @submit.prevent="handleSubmit">
        <label>
          <span>Email</span>
          <input v-model="email" type="email" autocomplete="email" placeholder="coach@example.com" />
        </label>

        <label>
          <span>Password</span>
          <input v-model="password" type="password" autocomplete="new-password" placeholder="Minimum 8 characters" />
        </label>

        <label>
          <span>Role</span>
          <select v-model="role">
            <option value="Coach">Coach</option>
            <option value="Administrator">Administrator</option>
          </select>
        </label>

        <p v-if="errorMessage" class="error-message">{{ errorMessage }}</p>
        <p v-if="successMessage" class="success-message">{{ successMessage }}</p>

        <button type="submit" :disabled="isSubmitting">
          {{ isSubmitting ? 'Registering...' : 'Create account' }}
        </button>
      </form>

      <p class="switch-link">
        Already registered?
        <NuxtLink to="/login">Login</NuxtLink>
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
  color: #86efac;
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

.auth-form input,
.auth-form select {
  padding: 0.8rem 0.9rem;
  border: 1px solid rgba(148, 163, 184, 0.3);
  border-radius: 0.7rem;
  background: rgba(15, 23, 42, 0.9);
  color: #f8fafc;
}

.auth-form input:focus,
.auth-form select:focus {
  outline: 2px solid rgba(34, 197, 94, 0.4);
  border-color: rgba(134, 239, 172, 0.8);
}

button {
  padding: 0.9rem 1rem;
  border: 0;
  border-radius: 0.8rem;
  background: linear-gradient(135deg, #22c55e, #16a34a);
  color: #052e16;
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

.success-message {
  margin: 0;
  color: #86efac;
  font-size: 0.9rem;
}

.switch-link {
  margin-top: 1.25rem;
  color: #cbd5e1;
  text-align: center;
}

.switch-link a {
  color: #86efac;
  text-decoration: none;
}
</style>
