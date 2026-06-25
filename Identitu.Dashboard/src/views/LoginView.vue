<template>
  <div class="login-wrap">
    <div class="card login-card">
      <div class="login-head">
        <span class="brand-mark" aria-hidden="true">◧</span>
        <h1>Acceso del propietario</h1>
        <p class="login-sub">Accede al panel de actividad de tus Salas.</p>
      </div>

      <form @submit.prevent="submit">
        <label class="field">
          <span>Usuario</span>
          <input class="input" v-model="login" autocomplete="username" />
        </label>
        <label class="field">
          <span>Contraseña</span>
          <input
            class="input"
            v-model="password"
            type="password"
            autocomplete="current-password"
            required
            minlength="8"
          />
        </label>

        <p v-if="needsPassword" class="hint">
          Primer acceso — elige una contraseña. Al enviarla se establecerá y se iniciará sesión.
        </p>
        <p v-if="error" class="error-text">{{ error }}</p>

        <button class="btn btn-primary login-btn" type="submit" :disabled="busy">
          {{ busy ? 'Espera…' : needsPassword ? 'Establecer contraseña e iniciar sesión' : 'Iniciar sesión' }}
        </button>
      </form>
    </div>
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
      if (!ok) { error.value = 'No se pudo establecer la contraseña.'; return }
    }
    const result = await auth.login(login.value, password.value)
    if (result === 'ok') { router.push({ name: 'dashboard' }); return }
    if (result === 'needs-password') { needsPassword.value = true; return }
    error.value = 'Usuario o contraseña no válidos.'
  } finally {
    busy.value = false
  }
}
</script>

<style scoped>
.login-wrap {
  min-height: calc(100vh - 64px);
  display: grid;
  place-items: center;
  padding: var(--space-6) var(--space-4);
}
.login-card {
  width: 100%;
  max-width: 380px;
  padding: var(--space-6);
  box-shadow: var(--shadow-lg);
}
.login-head { display: grid; gap: 0.35rem; margin-bottom: var(--space-5); }
.brand-mark {
  color: var(--accent);
  font-size: 1.6rem;
  line-height: 1;
  margin-bottom: var(--space-2);
}
.login-head h1 { font-size: 1.35rem; }
.login-sub { color: var(--text-muted); font-size: 0.9rem; }

form { display: grid; gap: var(--space-4); }
.login-btn { margin-top: var(--space-2); width: 100%; padding-top: 0.7rem; padding-bottom: 0.7rem; }
.hint { color: var(--text-muted); font-size: 0.85rem; }
</style>
