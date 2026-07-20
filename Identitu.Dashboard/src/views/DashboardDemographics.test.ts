import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import DashboardView from './DashboardView.vue'
import { useDashboardFiltersStore } from '../stores/dashboardFilters'

const apiMock = vi.fn()
vi.mock('../api/client', () => ({ api: (...args: unknown[]) => apiMock(...args) }))

const chartStubs = {
  MonthlyTrendChart: true, SalaBreakdownChart: true,
  MonthlyBySalaChart: true, TopVisitorsChart: true,
}

function jsonRes(body: unknown) {
  return { ok: true, json: async () => body } as unknown as Response
}

function stubApi() {
  apiMock.mockImplementation((path: string) => {
    if (path.startsWith('/api/stats/salas')) return Promise.resolve(jsonRes(['Sala1']))
    if (path.startsWith('/api/stats/nationalities')) return Promise.resolve(jsonRes(['ES', 'RO']))
    if (path.startsWith('/api/stats/entries')) return Promise.resolve(jsonRes({ items: [], total: 0 }))
    if (path.startsWith('/api/stats/visitors')) return Promise.resolve(jsonRes([]))
    return Promise.resolve(jsonRes(null))
  })
}

const callsTo = (fragment: string) =>
  apiMock.mock.calls.map(c => c[0] as string).filter(p => p.includes(fragment))

const mountDash = () =>
  mount(DashboardView, { global: { stubs: { RouterLink: RouterLinkStub, ...chartStubs } } })

describe('DashboardView demographic filters', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    apiMock.mockReset()
    stubApi()
  })

  it('renders a sex select with the three stored values plus a catch-all', async () => {
    const wrapper = mountDash()
    await flushPromises()

    const values = wrapper.find('.sex-select').findAll('option').map(o => o.attributes('value'))
    expect(values).toEqual(['', 'M', 'F', 'X'])
  })

  it('builds the nationality select from the codes actually in use', async () => {
    const wrapper = mountDash()
    await flushPromises()

    const options = wrapper.find('.nationality-select').findAll('option')
    expect(options.map(o => o.attributes('value'))).toEqual(['', 'ES', 'RO'])
    // Codes are rendered as Spanish names so the dropdown is readable.
    expect(options[1].text()).toBe('España')
    expect(options[2].text()).toBe('Rumanía')
  })

  it('falls back to the raw code for a nationality with no Spanish name mapped', async () => {
    apiMock.mockImplementation((path: string) => {
      if (path.startsWith('/api/stats/nationalities')) return Promise.resolve(jsonRes(['ZZ']))
      if (path.startsWith('/api/stats/salas')) return Promise.resolve(jsonRes([]))
      if (path.startsWith('/api/stats/entries')) return Promise.resolve(jsonRes({ items: [], total: 0 }))
      if (path.startsWith('/api/stats/visitors')) return Promise.resolve(jsonRes([]))
      return Promise.resolve(jsonRes(null))
    })
    const wrapper = mountDash()
    await flushPromises()

    expect(wrapper.find('.nationality-select').findAll('option')[1].text()).toBe('ZZ')
  })

  it('sends both filters to entries, visitors and overview when applied', async () => {
    const wrapper = mountDash()
    await flushPromises()
    apiMock.mockClear()

    await wrapper.find('.sex-select').setValue('F')
    await wrapper.find('.nationality-select').setValue('RO')
    await wrapper.find('.apply-btn').trigger('click')
    await flushPromises()

    for (const fragment of ['/api/stats/entries', '/api/stats/visitors', '/api/stats/overview']) {
      const call = callsTo(fragment)[0]
      expect(call, fragment).toContain('sex=F')
      expect(call, fragment).toContain('nationality=RO')
    }
  })

  it('omits the params entirely when set back to "todos"', async () => {
    const wrapper = mountDash()
    await flushPromises()

    await wrapper.find('.sex-select').setValue('F')
    await wrapper.find('.apply-btn').trigger('click')
    await flushPromises()
    apiMock.mockClear()

    await wrapper.find('.sex-select').setValue('')
    await wrapper.find('.apply-btn').trigger('click')
    await flushPromises()

    expect(callsTo('/api/stats/entries')[0]).not.toContain('sex=')
  })

  // Same reason the other filters live in the store: the view unmounts when you
  // navigate to a visitor profile, and the selection must survive coming back.
  it('restores the selections from the store on remount', async () => {
    const store = useDashboardFiltersStore()
    store.sex = 'M'
    store.nationality = 'ES'

    const wrapper = mountDash()
    await flushPromises()

    expect((wrapper.find('.sex-select').element as HTMLSelectElement).value).toBe('M')
    expect((wrapper.find('.nationality-select').element as HTMLSelectElement).value).toBe('ES')
    expect(callsTo('/api/stats/entries')[0]).toContain('sex=M')
  })

  it('includes the filters in the debounced visitor search', async () => {
    vi.useFakeTimers()
    const wrapper = mountDash()
    await flushPromises()

    await wrapper.find('.sex-select').setValue('M')
    await wrapper.find('.apply-btn').trigger('click')
    await flushPromises()
    apiMock.mockClear()

    await wrapper.find('.search-input').setValue('fern')
    vi.advanceTimersByTime(300)
    await flushPromises()

    const call = callsTo('/api/stats/visitors')[0]
    expect(call).toContain('q=fern')
    expect(call).toContain('sex=M')
    vi.useRealTimers()
  })
})
