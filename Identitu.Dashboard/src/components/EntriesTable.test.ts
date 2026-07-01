import { mount, RouterLinkStub } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import EntriesTable from './EntriesTable.vue'

const items = [
  { id: 1, fecha: '2026-01-01T10:00:00', code: 'a', name: 'Ana', surname: 'Ruiz', sala: 'Sala1', tipoDocumento: 'DNI', tipo: 'in' },
  { id: 2, fecha: '2026-01-02T11:00:00', code: 'b', name: 'Bob', surname: 'Diaz', sala: 'Sala2', tipoDocumento: 'DNI', tipo: 'in' },
]

function mountTable() {
  return mount(EntriesTable, {
    props: { items },
    global: { stubs: { RouterLink: RouterLinkStub } },
  })
}

describe('EntriesTable', () => {
  it('renders one row per entry', () => {
    const wrapper = mountTable()
    expect(wrapper.findAll('tbody tr')).toHaveLength(2)
    expect(wrapper.text()).toContain('Ana')
  })

  it('links each entry name to the visitor profile by code', () => {
    const wrapper = mountTable()
    const links = wrapper.findAllComponents(RouterLinkStub)
    expect(links[0].props('to')).toEqual({ name: 'visitor-profile', params: { code: 'a' } })
    expect(links[1].props('to')).toEqual({ name: 'visitor-profile', params: { code: 'b' } })
  })
})
