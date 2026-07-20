import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import MonthlyBySalaChart from './MonthlyBySalaChart.vue'
import MonthlyTrendChart from './MonthlyTrendChart.vue'
import SalaBreakdownChart from './SalaBreakdownChart.vue'
import TopVisitorsChart from './TopVisitorsChart.vue'
import WeekHourHeatmap from './WeekHourHeatmap.vue'

// Empty inputs must render the empty-state (and never reach the canvas chart,
// which jsdom can't paint). Non-empty rendering is covered by the pure
// transform tests + the live app.
describe('chart empty-states', () => {
  it('MonthlyTrendChart shows empty-state with no values', () => {
    const w = mount(MonthlyTrendChart, { props: { months: [], values: [] } })
    expect(w.find('.empty-state').exists()).toBe(true)
  })

  it('MonthlyTrendChart shows empty-state when every month is zero', () => {
    const w = mount(MonthlyTrendChart, { props: { months: ['2026-01', '2026-02'], values: [0, 0] } })
    expect(w.find('.empty-state').exists()).toBe(true)
  })

  it('SalaBreakdownChart shows empty-state with no salas', () => {
    const w = mount(SalaBreakdownChart, { props: { salaTotals: [] } })
    expect(w.find('.empty-state').exists()).toBe(true)
  })

  it('MonthlyBySalaChart shows empty-state with no series', () => {
    const w = mount(MonthlyBySalaChart, { props: { months: [], series: [] } })
    expect(w.find('.empty-state').exists()).toBe(true)
  })

  it('TopVisitorsChart shows empty-state with no visitors', () => {
    const w = mount(TopVisitorsChart, { props: { visitors: [] } })
    expect(w.find('.empty-state').exists()).toBe(true)
  })

  it('WeekHourHeatmap shows empty-state with no cells', () => {
    const w = mount(WeekHourHeatmap, { props: { cells: [] } })
    expect(w.find('.empty-state').exists()).toBe(true)
  })
})
