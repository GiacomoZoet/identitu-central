import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import VisitorProfileView from './VisitorProfileView.vue'

const apiMock = vi.fn()
vi.mock('../api/client', () => ({ api: (...args: unknown[]) => apiMock(...args) }))

function jsonRes(status: number, body: unknown) {
  return { ok: status < 400, status, json: async () => body } as unknown as Response
}

const profileBody = {
  code: '00000000T', name: 'JOSE', surname: 'FERNANDEZ', documentType: 'DNI/NIF',
  dateOfBirth: '1986-03-16', email: 'jose@example.com', phone: '600123456',
  totalEntries: 3, firstSeen: '2026-01-01T09:00:00', lastSeen: '2026-01-03T09:00:00',
  bySala: [{ sala: 'Sala1', count: 2 }, { sala: 'Sala2', count: 1 }],
}

function stubApi(profileStatus = 200) {
  apiMock.mockImplementation((path: string) => {
    if (path.includes('/entries')) return Promise.resolve(jsonRes(200, { items: [], total: 0 }))
    if (path.startsWith('/api/stats/visitors/'))
      return Promise.resolve(jsonRes(profileStatus, profileStatus === 200 ? profileBody : null))
    return Promise.resolve(jsonRes(404, null))
  })
}

function mountView(code = '00000000T') {
  return mount(VisitorProfileView, {
    props: { code },
    global: { stubs: { RouterLink: RouterLinkStub } },
  })
}

describe('VisitorProfileView', () => {
  beforeEach(() => {
    apiMock.mockReset()
  })

  it('renders identity, KPI totals, and per-sala breakdown', async () => {
    stubApi()
    const wrapper = mountView()
    await flushPromises()

    expect(wrapper.text()).toContain('JOSE FERNANDEZ')
    expect(wrapper.text()).toContain('00000000T')
    expect(wrapper.text()).toContain('16/03/1986')
    expect(wrapper.text()).toContain('jose@example.com')
    expect(wrapper.text()).toContain('3') // totalEntries
    expect(wrapper.text()).toContain('Sala1')
    expect(wrapper.text()).toContain('Sala2')
  })

  it('shows a not-found state on 404', async () => {
    stubApi(404)
    const wrapper = mountView()
    await flushPromises()

    expect(wrapper.text()).toContain('Visitante no encontrado')
  })

  it('fetches entries for the given code on mount', async () => {
    stubApi()
    mountView('00000000T')
    await flushPromises()

    const entryCall = apiMock.mock.calls.map(c => c[0] as string).find(p => p.includes('/entries'))
    expect(entryCall).toContain('/api/stats/visitors/00000000T/entries')
  })
})
