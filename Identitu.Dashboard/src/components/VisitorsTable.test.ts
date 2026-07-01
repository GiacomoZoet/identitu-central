import { mount, RouterLinkStub } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import VisitorsTable, { type Visitor } from './VisitorsTable.vue'

function makeVisitors(n: number): Visitor[] {
  return Array.from({ length: n }, (_, i) => ({
    code: String(i),
    name: `Name${i}`,
    surname: 'X',
    entryCount: i,
    firstSeen: '2026-01-01T10:00:00',
    lastSeen: '2026-01-02T10:00:00',
  }))
}

function mountTable(items: Visitor[]) {
  return mount(VisitorsTable, {
    props: { items },
    global: { stubs: { RouterLink: RouterLinkStub } },
  })
}

describe('VisitorsTable', () => {
  it('renders at most 100 rows even with thousands of visitors', () => {
    const wrapper = mountTable(makeVisitors(3000))
    expect(wrapper.findAll('tbody tr')).toHaveLength(100)
    expect(wrapper.text()).toContain('1–100')
    expect(wrapper.text()).toContain('de 3000')
  })

  it('advances to the next 100-row slice', async () => {
    const wrapper = mountTable(makeVisitors(250))
    expect(wrapper.text()).toContain('Name0')
    expect(wrapper.text()).not.toContain('Name100')

    await wrapper.find('.pager button:last-child').trigger('click')
    expect(wrapper.text()).toContain('Name100')
    expect(wrapper.text()).not.toContain('Name0')
    expect(wrapper.text()).toContain('101–200')
  })

  it('disables Prev on the first page and Next on the last', async () => {
    const wrapper = mountTable(makeVisitors(150))
    const [prev, next] = wrapper.findAll('.pager button')
    expect((prev.element as HTMLButtonElement).disabled).toBe(true)
    expect((next.element as HTMLButtonElement).disabled).toBe(false)

    await next.trigger('click')
    expect((prev.element as HTMLButtonElement).disabled).toBe(false)
    expect((next.element as HTMLButtonElement).disabled).toBe(true)
  })

  it('shows no pager when 100 or fewer visitors', () => {
    const wrapper = mountTable(makeVisitors(100))
    expect(wrapper.find('.pager').exists()).toBe(false)
  })

  it('resets to the first page when the dataset changes', async () => {
    const wrapper = mountTable(makeVisitors(250))
    await wrapper.find('.pager button:last-child').trigger('click')
    expect(wrapper.text()).toContain('101–200')

    await wrapper.setProps({ items: makeVisitors(250) })
    expect(wrapper.text()).toContain('1–100')
  })

  it('links each visitor name to their profile by code', () => {
    const wrapper = mountTable(makeVisitors(1))
    const link = wrapper.findComponent(RouterLinkStub)
    expect(link.props('to')).toEqual({ name: 'visitor-profile', params: { code: '0' } })
  })
})
