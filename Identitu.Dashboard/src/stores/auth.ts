import { defineStore } from 'pinia'
import { ref } from 'vue'

export type LoginResult = 'ok' | 'needs-password' | 'invalid'

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string | null>(localStorage.getItem('owner_token'))

  async function login(login: string, password: string): Promise<LoginResult> {
    const res = await fetch('/api/auth/owner/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ login, password }),
    })
    if (res.status === 409) return 'needs-password'
    if (!res.ok) return 'invalid'
    const data = await res.json()
    token.value = data.token
    localStorage.setItem('owner_token', data.token)
    return 'ok'
  }

  async function setPassword(login: string, newPassword: string): Promise<boolean> {
    const res = await fetch('/api/auth/owner/set-password', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ login, newPassword }),
    })
    return res.status === 204
  }

  function logout() {
    token.value = null
    localStorage.removeItem('owner_token')
  }

  return { token, login, setPassword, logout }
})
