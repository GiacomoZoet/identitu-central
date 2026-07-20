// Pure shape transforms from API payloads to Chart.js dataset structures.
// Kept free of Chart.js/DOM so they're unit-testable; the .vue wrappers add
// only options and theming.
import { monthLabel } from './chartTheme'

export interface SalaCount { sala: string; count: number }
export interface SalaSeries { sala: string; counts: number[] }
export interface TopVisitor { code: string; name: string; surname: string; count: number }
export interface HeatCell { day: number; hour: number; count: number }

export function trendData(months: string[], values: number[], label: string, color: string) {
  return {
    labels: months.map(monthLabel),
    datasets: [{ label, data: values, borderColor: color, backgroundColor: color }],
  }
}

export function bySalaData(salaTotals: SalaCount[], colors: Record<string, string>) {
  return {
    labels: salaTotals.map(s => s.sala),
    datasets: [{
      data: salaTotals.map(s => s.count),
      backgroundColor: salaTotals.map(s => colors[s.sala]),
    }],
  }
}

export function monthlyBySalaData(months: string[], series: SalaSeries[], colors: Record<string, string>) {
  return {
    labels: months.map(monthLabel),
    datasets: series.map(s => ({
      label: s.sala,
      data: s.counts,
      backgroundColor: colors[s.sala],
    })),
  }
}

export function topVisitorsData(visitors: TopVisitor[], color: string) {
  return {
    labels: visitors.map(v => `${v.name} ${v.surname}`.trim() || v.code),
    datasets: [{ data: visitors.map(v => v.count), backgroundColor: color }],
  }
}

export function heatmapMatrix(cells: HeatCell[]): { points: { x: number; y: number; v: number }[]; max: number } {
  const points = cells.map(c => ({ x: c.hour, y: c.day, v: c.count }))
  const max = cells.reduce((m, c) => Math.max(m, c.count), 0)
  return { points, max }
}
