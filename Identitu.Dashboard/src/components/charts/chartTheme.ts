// Shared Chart.js setup + theming glue. Charts are canvas, so they can't
// inherit CSS variables directly — this module reads the app's design tokens
// and hands charts a palette that tracks the light/dark theme.
import {
  ArcElement,
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  DoughnutController,
  Legend,
  LineController,
  LineElement,
  LinearScale,
  PointElement,
  Tooltip,
} from 'chart.js'
import { MatrixController, MatrixElement } from 'chartjs-chart-matrix'
import { computed } from 'vue'
import { useTheme, type Theme } from '../../composables/useTheme'

Chart.register(
  BarController, BarElement,
  LineController, LineElement, PointElement,
  DoughnutController, ArcElement,
  MatrixController, MatrixElement,
  CategoryScale, LinearScale,
  Tooltip, Legend,
)

// Categorical palette (dataviz reference instance), one column per theme,
// validated against the app surfaces. Slot order is the CVD-safety mechanism.
const CATEGORICAL: Record<Theme, string[]> = {
  light: ['#2a78d6', '#1baf7a', '#eda100', '#008300', '#4a3aa7', '#e34948', '#e87ba4', '#eb6834'],
  dark: ['#3987e5', '#199e70', '#c98500', '#008300', '#9085e9', '#e66767', '#d55181', '#d95926'],
}
// Salas beyond the palette fold into one neutral color rather than cycling hues.
const OVERFLOW: Record<Theme, string> = { light: '#898781', dark: '#898781' }

const MONTHS_ES = ['ene', 'feb', 'mar', 'abr', 'may', 'jun', 'jul', 'ago', 'sep', 'oct', 'nov', 'dic']
const DAYS_ES = ['Dom', 'Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb']

export function categoricalPalette(theme: Theme): string[] {
  return CATEGORICAL[theme]
}

/** 'yyyy-MM' -> 'ene 2026' (parsed by hand to avoid timezone drift). */
export function monthLabel(key: string): string {
  const [y, m] = key.split('-')
  const idx = Number(m) - 1
  return MONTHS_ES[idx] ? `${MONTHS_ES[idx]} ${y}` : key
}

/** 0..6 (Sunday-first, matching JS getDay / .NET DayOfWeek) -> 'Lun'. */
export function dayLabel(day: number): string {
  return DAYS_ES[day] ?? String(day)
}

/** 0..23 -> '09h'. */
export function hourLabel(hour: number): string {
  return `${String(hour).padStart(2, '0')}h`
}

/**
 * Map each sala to a color, assigned by alphabetical sala name rather than by
 * count/rank — so the pie (sorted by count) and the comparison bars (sorted by
 * name) agree, and re-rendering the same set never repaints. Pass the *full*
 * sala set so survivors keep their color when a filter narrows the view.
 */
export function assignSalaColors(salas: string[], theme: Theme): Record<string, string> {
  const palette = CATEGORICAL[theme]
  const ordered = [...new Set(salas)].sort((a, b) => a.localeCompare(b, 'es'))
  const out: Record<string, string> = {}
  ordered.forEach((sala, i) => {
    out[sala] = i < palette.length ? palette[i] : OVERFLOW[theme]
  })
  return out
}

function readToken(name: string, fallback: string): string {
  if (typeof window === 'undefined' || typeof getComputedStyle !== 'function') return fallback
  const v = getComputedStyle(document.documentElement).getPropertyValue(name).trim()
  return v || fallback
}

export interface ChartChrome {
  theme: Theme
  text: string
  muted: string
  grid: string
  surface: string
  accent: string
}

/** Reactive chrome colors read from the design tokens; recomputes on theme change. */
export function useChartChrome() {
  const { theme } = useTheme()
  return computed<ChartChrome>(() => ({
    theme: theme.value,
    text: readToken('--text', theme.value === 'dark' ? '#e8eaf0' : '#161a22'),
    muted: readToken('--text-muted', '#677088'),
    grid: readToken('--border', theme.value === 'dark' ? '#242a37' : '#e6e9f0'),
    surface: readToken('--surface', theme.value === 'dark' ? '#14171f' : '#ffffff'),
    accent: readToken('--accent', theme.value === 'dark' ? '#5cc0ea' : '#48b3e3'),
  }))
}

/** Sequential single-hue (accent) fill for the heatmap: alpha grows with magnitude. */
export function heatColor(t: number, accent: string): string {
  const clamped = Math.max(0, Math.min(1, t))
  const alpha = t <= 0 ? 0 : 0.1 + 0.85 * clamped
  return withAlpha(accent, alpha)
}

function withAlpha(hex: string, alpha: number): string {
  const h = hex.replace('#', '')
  const r = parseInt(h.slice(0, 2), 16)
  const g = parseInt(h.slice(2, 4), 16)
  const b = parseInt(h.slice(4, 6), 16)
  return `rgba(${r}, ${g}, ${b}, ${alpha.toFixed(3)})`
}
