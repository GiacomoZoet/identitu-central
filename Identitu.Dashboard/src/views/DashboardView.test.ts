import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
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
    if (path.startsWith('/api/stats/overview'))
      return Promise.resolve(
        jsonRes({ months: [], totals: [], series: [], salaTotals: [], topVisitors: [] }),
      )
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
    setActivePinia(createPinia())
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

describe('DashboardView sala filter', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    stubApi()
  })

  it('re-queries entries and visitors as soon as a sala is picked, without Aplicar', async () => {
    const wrapper = mount(DashboardView, { global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()
    apiMock.mockClear()

    await wrapper.find('select').setValue('Sala1')
    await flushPromises()

    expect(entryCalls().some(p => p.includes('sala=Sala1'))).toBe(true)
    expect(visitorCalls().some(p => p.includes('sala=Sala1'))).toBe(true)
  })

  it('drops the sala param when switching back to all salas', async () => {
    const wrapper = mount(DashboardView, { global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()

    await wrapper.find('select').setValue('Sala1')
    await flushPromises()
    apiMock.mockClear()

    await wrapper.find('select').setValue('')
    await flushPromises()

    expect(entryCalls()).not.toHaveLength(0)
    expect(entryCalls().every(p => !p.includes('sala='))).toBe(true)
  })
})

describe('DashboardView filter persistence', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    stubApi()
  })

  it('remembers the date range and sala across an unmount/remount (e.g. navigating to a profile and back)', async () => {
    const wrapper1 = mount(DashboardView, { global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()

    const dateInputs = wrapper1.findAll('input[type="date"]')
    await dateInputs[0].setValue('2026-02-01')
    await dateInputs[1].setValue('2026-02-15')
    await wrapper1.find('select').setValue('Sala1')
    wrapper1.unmount()

    // Same active Pinia instance persists across the unmount, exactly like a real
    // route navigation away from and back to the dashboard.
    const wrapper2 = mount(DashboardView, { global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()

    const dateInputs2 = wrapper2.findAll('input[type="date"]')
    expect((dateInputs2[0].element as HTMLInputElement).value).toBe('2026-02-01')
    expect((dateInputs2[1].element as HTMLInputElement).value).toBe('2026-02-15')
    expect((wrapper2.find('select').element as HTMLSelectElement).value).toBe('Sala1')
  })
})
