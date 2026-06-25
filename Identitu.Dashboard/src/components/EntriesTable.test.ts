import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import EntriesTable from './EntriesTable.vue'

describe('EntriesTable', () => {
  it('renders one row per entry', () => {
    const wrapper = mount(EntriesTable, {
      props: {
        items: [
          { id: 1, fecha: '2026-01-01T10:00:00', code: 'a', name: 'Ana', surname: 'Ruiz', sala: 'Sala1', tipoDocumento: 'DNI', tipo: 'in' },
          { id: 2, fecha: '2026-01-02T11:00:00', code: 'b', name: 'Bob', surname: 'Diaz', sala: 'Sala2', tipoDocumento: 'DNI', tipo: 'in' },
        ],
      },
    })
    expect(wrapper.findAll('tbody tr')).toHaveLength(2)
    expect(wrapper.text()).toContain('Ana')
  })
})
