import { describe, expect, it } from 'vitest'
import { assignSalaColors, categoricalPalette, dayLabel, hourLabel, monthLabel } from './chartTheme'

describe('monthLabel', () => {
  it('formats a "yyyy-MM" key as a Spanish short month + year', () => {
    expect(monthLabel('2026-01')).toBe('ene 2026')
    expect(monthLabel('2026-12')).toBe('dic 2026')
    expect(monthLabel('2025-08')).toBe('ago 2025')
  })
})

describe('dayLabel', () => {
  it('maps 0..6 (Sunday-first) to Spanish weekday abbreviations', () => {
    expect(dayLabel(0)).toBe('Dom')
    expect(dayLabel(1)).toBe('Lun')
    expect(dayLabel(6)).toBe('Sáb')
  })
})

describe('hourLabel', () => {
  it('zero-pads the hour with an h suffix', () => {
    expect(hourLabel(0)).toBe('00h')
    expect(hourLabel(9)).toBe('09h')
    expect(hourLabel(14)).toBe('14h')
  })
})

describe('assignSalaColors', () => {
  it('assigns palette slots by alphabetical sala name, not input order', () => {
    const palette = categoricalPalette('light')
    const colors = assignSalaColors(['Zeta', 'Alpha', 'Beta'], 'light')
    expect(colors.Alpha).toBe(palette[0])
    expect(colors.Beta).toBe(palette[1])
    expect(colors.Zeta).toBe(palette[2])
  })

  it('is independent of input order and rank (color follows the entity, not position)', () => {
    // Same set, different orders (e.g. sorted by count vs by name) -> same colors.
    const byName = assignSalaColors(['Alpha', 'Beta', 'Gamma'], 'light')
    const byCount = assignSalaColors(['Gamma', 'Alpha', 'Beta'], 'light')
    expect(byCount).toEqual(byName)
  })

  it('folds salas beyond the palette size into a single neutral color', () => {
    const many = Array.from({ length: 10 }, (_, i) => `S${String(i).padStart(2, '0')}`)
    const colors = assignSalaColors(many, 'light')
    const palette = categoricalPalette('light')
    // First 8 get distinct palette slots; the 9th and 10th share the overflow color.
    expect(colors.S08).toBe(colors.S09)
    expect(palette).not.toContain(colors.S08)
  })
})
