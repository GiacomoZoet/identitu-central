<template>
  <AppHeader>
    <template #actions>
      <button v-if="auth.token" class="btn btn-ghost sign-out" type="button" @click="signOut">
        Cerrar sesión
      </button>
    </template>
  </AppHeader>

  <main class="app-main">
    <RouterView />
  </main>
</template>

<script setup lang="ts">
import { useRouter } from 'vue-router'
import AppHeader from './components/AppHeader.vue'
import { useAuthStore } from './stores/auth'

const auth = useAuthStore()
const router = useRouter()

function signOut() {
  auth.logout()
  router.push({ name: 'login' })
}
</script>

<style scoped>
.app-main {
  min-height: calc(100vh - 64px);
}
.sign-out { font-size: 0.85rem; }
</style>
