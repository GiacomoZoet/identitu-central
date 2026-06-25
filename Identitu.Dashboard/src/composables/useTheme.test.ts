import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { resolveInitialTheme, useTheme } from './useTheme'

describe('resolveInitialTheme', () => {
  beforeEach(() => {
    localStorage.clear()
    document.documentElement.removeAttribute('data-theme')
    // @ts-expect-error reset any mock from prior tests
    delete window.matchMedia
  })
  afterEach(() => vi.restoreAllMocks())

  it('uses a stored explicit choice', () => {
    localStorage.setItem('identitu-theme', 'dark')
    expect(resolveInitialTheme()).toBe('dark')
  })

  it('falls back to the system preference when nothing is stored', () => {
    window.matchMedia = vi.fn().mockReturnValue({ matches: true }) as unknown as typeof window.matchMedia
    expect(resolveInitialTheme()).toBe('dark')
  })

  it('defaults to light when there is no stored choice and no system signal', () => {
    expect(resolveInitialTheme()).toBe('light')
  })
})

describe('useTheme', () => {
  it('persists the chosen theme and applies it to the document', () => {
    const { setTheme } = useTheme()
    setTheme('dark')
    expect(localStorage.getItem('identitu-theme')).toBe('dark')
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark')

    setTheme('light')
    expect(localStorage.getItem('identitu-theme')).toBe('light')
    expect(document.documentElement.getAttribute('data-theme')).toBe('light')
  })

  it('toggle flips between light and dark', () => {
    const { theme, setTheme, toggle } = useTheme()
    setTheme('light')
    toggle()
    expect(theme.value).toBe('dark')
    toggle()
    expect(theme.value).toBe('light')
  })
})
