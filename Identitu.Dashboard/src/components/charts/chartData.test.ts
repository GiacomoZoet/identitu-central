import { describe, expect, it } from 'vitest'
import { bySalaData, heatmapMatrix, monthlyBySalaData, topVisitorsData, trendData } from './chartData'

describe('trendData', () => {
  it('labels months and carries the values as one dataset', () => {
    const d = trendData(['2026-01', '2026-02'], [3, 5], 'Entradas', '#48b3e3')
    expect(d.labels).toEqual(['ene 2026', 'feb 2026'])
    expect(d.datasets).toHaveLength(1)
    expect(d.datasets[0].data).toEqual([3, 5])
    expect(d.datasets[0].label).toBe('Entradas')
  })
})

describe('bySalaData', () => {
  it('aligns each slice color to its sala by name', () => {
    const colors = { Sala1: '#111111', Sala2: '#222222' }
    const d = bySalaData([{ sala: 'Sala2', count: 9 }, { sala: 'Sala1', count: 4 }], colors)
    expect(d.labels).toEqual(['Sala2', 'Sala1'])
    expect(d.datasets[0].data).toEqual([9, 4])
    expect(d.datasets[0].backgroundColor).toEqual(['#222222', '#111111'])
  })
})

describe('monthlyBySalaData', () => {
  it('makes one dataset per sala, colored by name, aligned to months', () => {
    const colors = { Sala1: '#111111', Sala2: '#222222' }
    const d = monthlyBySalaData(
      ['2026-01', '2026-02'],
      [{ sala: 'Sala1', counts: [1, 2] }, { sala: 'Sala2', counts: [0, 3] }],
      colors,
    )
    expect(d.labels).toEqual(['ene 2026', 'feb 2026'])
    expect(d.datasets.map(ds => ds.label)).toEqual(['Sala1', 'Sala2'])
    expect(d.datasets[0].data).toEqual([1, 2])
    expect(d.datasets[0].backgroundColor).toBe('#111111')
    expect(d.datasets[1].backgroundColor).toBe('#222222')
  })
})

describe('topVisitorsData', () => {
  it('labels bars with the full name, falling back to the code', () => {
    const d = topVisitorsData(
      [{ code: 'A1', name: 'JOSE', surname: 'PEREZ', count: 7 }, { code: 'B2', name: '', surname: '', count: 2 }],
      '#48b3e3',
    )
    expect(d.labels).toEqual(['JOSE PEREZ', 'B2'])
    expect(d.datasets[0].data).toEqual([7, 2])
  })
})

describe('heatmapMatrix', () => {
  it('maps sparse cells to {x:hour, y:day, v:count} points and reports the max', () => {
    const { points, max } = heatmapMatrix([
      { day: 1, hour: 9, count: 2 },
      { day: 2, hour: 14, count: 5 },
    ])
    expect(max).toBe(5)
    expect(points).toContainEqual({ x: 9, y: 1, v: 2 })
    expect(points).toContainEqual({ x: 14, y: 2, v: 5 })
  })

  it('reports max 0 for an empty heatmap', () => {
    expect(heatmapMatrix([]).max).toBe(0)
  })
})
