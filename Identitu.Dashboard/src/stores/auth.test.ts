import { setActivePinia, createPinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useAuthStore } from './auth'

describe('auth store', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    localStorage.clear()
    vi.restoreAllMocks()
  })

  it('stores token in localStorage on successful login', async () => {
    vi.stubGlobal('fetch', vi.fn(async () =>
      new Response(JSON.stringify({ token: 'abc' }), { status: 200 })))

    const store = useAuthStore()
    const result = await store.login('admin', 'pw')

    expect(result).toBe('ok')
    expect(store.token).toBe('abc')
    expect(localStorage.getItem('owner_token')).toBe('abc')
  })

  it('returns needs-password on 409', async () => {
    vi.stubGlobal('fetch', vi.fn(async () =>
      new Response(JSON.stringify({ error: 'PASSWORD_NOT_SET' }), { status: 409 })))

    const store = useAuthStore()
    expect(await store.login('admin', 'pw')).toBe('needs-password')
  })

  it('returns invalid on 401', async () => {
    vi.stubGlobal('fetch', vi.fn(async () =>
      new Response(JSON.stringify({ error: 'INVALID_CREDENTIALS' }), { status: 401 })))

    const store = useAuthStore()
    expect(await store.login('admin', 'pw')).toBe('invalid')
  })

  it('clears token on logout', () => {
    localStorage.setItem('owner_token', 'abc')
    const store = useAuthStore()
    store.logout()
    expect(store.token).toBeNull()
    expect(localStorage.getItem('owner_token')).toBeNull()
  })
})
