<template>
  <div class="login">
    <h1>Owner Dashboard</h1>
    <form @submit.prevent="submit">
      <label>Login <input v-model="login" autocomplete="username" /></label>
      <label>Password
        <input v-model="password" type="password" autocomplete="current-password" required minlength="8" />
      </label>
      <p v-if="needsPassword" class="hint">
        First login — choose a password. Submitting will set it, then log you in.
      </p>
      <p v-if="error" class="error">{{ error }}</p>
      <button type="submit" :disabled="busy">{{ needsPassword ? 'Set password & sign in' : 'Sign in' }}</button>
    </form>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'

const auth = useAuthStore()
const router = useRouter()
const login = ref('')
const password = ref('')
const needsPassword = ref(false)
const error = ref('')
const busy = ref(false)

async function submit() {
  busy.value = true
  error.value = ''
  try {
    if (needsPassword.value) {
      const ok = await auth.setPassword(login.value, password.value)
      if (!ok) { error.value = 'Could not set password.'; return }
    }
    const result = await auth.login(login.value, password.value)
    if (result === 'ok') { router.push({ name: 'dashboard' }); return }
    if (result === 'needs-password') { needsPassword.value = true; return }
    error.value = 'Invalid login or password.'
  } finally {
    busy.value = false
  }
}
</script>

<style scoped>
.login { max-width: 320px; margin: 4rem auto; display: grid; gap: 1rem; }
form { display: grid; gap: 0.75rem; }
label { display: grid; gap: 0.25rem; }
.error { color: #b00020; }
.hint { color: #555; font-size: 0.9rem; }
</style>
