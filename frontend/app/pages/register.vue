<script setup lang="ts">
const { isAuthenticated } = useAuth();

if (isAuthenticated.value) {
  await navigateTo('/');
}
</script>

<template>
  <section class="auth-shell">
    <div class="auth-card">
      <div class="header-block">
        <p class="eyebrow">Accounts</p>
        <h1>Registration is closed</h1>
      </div>

      <p class="notice">
        Accounts are created by an academy administrator. Ask your administrator to set up your login,
        then sign in with the email and password they give you.
      </p>

      <p class="switch-link">
        Already have an account?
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

.notice {
  margin: 0;
  color: #cbd5e1;
  line-height: 1.6;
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
