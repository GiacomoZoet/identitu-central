export async function api(path: string, init: RequestInit = {}): Promise<Response> {
  const token = localStorage.getItem('owner_token')
  const headers = new Headers(init.headers)
  if (token) headers.set('Authorization', `Bearer ${token}`)
  if (init.body && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json')

  const res = await fetch(path, { ...init, headers })
  if (res.status === 401) {
    localStorage.removeItem('owner_token')
    if (location.pathname !== '/login') location.assign('/login')
  }
  return res
}
