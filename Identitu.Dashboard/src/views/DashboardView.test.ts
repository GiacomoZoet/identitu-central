import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import DashboardView from './DashboardView.vue'

const apiMock = vi.fn()
vi.mock('../api/client', () => ({ api: (...args: unknown[]) => apiMock(...args) }))

function jsonRes(body: unknown) {
  return { ok: true, json: async () => body } as unknown as Response
}

function stubApi() {
  apiMock.mockImplementation((path: string) => {
    if (path.startsWith('/api/stats/salas')) return Promise.resolve(jsonRes(['Sala1']))
    if (path.startsWith('/api/stats/entries')) return Promise.resolve(jsonRes({ items: [], total: 0 }))
    if (path.startsWith('/api/stats/visitors')) return Promise.resolve(jsonRes([]))
    return Promise.resolve(jsonRes(null))
  })
}

const visitorCalls = () =>
  apiMock.mock.calls.map(c => c[0] as string).filter(p => p.includes('/api/stats/visitors'))
const entryCalls = () =>
  apiMock.mock.calls.map(c => c[0] as string).filter(p => p.includes('/api/stats/entries'))

describe('DashboardView visitor search', () => {
  beforeEach(() => {
    apiMock.mockReset()
    stubApi()
  })

  it('re-queries visitors with q after typing, debounced, without re-fetching entries', async () => {
    vi.useFakeTimers()
    const wrapper = mount(DashboardView, { global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()
    apiMock.mockClear()

    await wrapper.find('.search-input').setValue('fern')
    expect(apiMock).not.toHaveBeenCalled() // debounced, nothing yet

    vi.advanceTimersByTime(300)
    await flushPromises()

    const vc = visitorCalls()
    expect(vc).toHaveLength(1)
    expect(vc[0]).toContain('q=fern')
    expect(entryCalls()).toHaveLength(0) // search must not reload entries
    vi.useRealTimers()
  })

  it('re-queries visitors without q when the search is cleared', async () => {
    vi.useFakeTimers()
    const wrapper = mount(DashboardView, { global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()

    await wrapper.find('.search-input').setValue('fern')
    vi.advanceTimersByTime(300)
    await flushPromises()
    apiMock.mockClear()

    await wrapper.find('.search-input').setValue('')
    vi.advanceTimersByTime(300)
    await flushPromises()

    const vc = visitorCalls()
    expect(vc).toHaveLength(1)
    expect(vc[0]).not.toContain('q=')
    vi.useRealTimers()
  })
})
