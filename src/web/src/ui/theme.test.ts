import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppThemeToggle from './AppThemeToggle.vue'
import { startTheme, themeStorageKey } from './theme'

type Listener = (event: { matches: boolean }) => void

function stubSystem(dark: boolean) {
  const listeners = new Set<Listener>()
  let current = dark
  vi.stubGlobal('matchMedia', (query: string) => ({
    media: query,
    get matches() {
      return query.includes('dark') && current
    },
    addEventListener: (_: string, l: Listener) => listeners.add(l),
    removeEventListener: (_: string, l: Listener) => listeners.delete(l),
  }))
  return {
    set(next: boolean) {
      current = next
      listeners.forEach((l) => l({ matches: next }))
    },
  }
}

const isDark = () => document.documentElement.classList.contains('dark')

beforeEach(() => localStorage.clear())
afterEach(() => {
  document.documentElement.classList.remove('dark')
  vi.unstubAllGlobals()
})

describe('theme', () => {
  it('uses the dark theme when the system is dark and nothing was chosen', () => {
    stubSystem(true)
    startTheme()
    expect(isDark()).toBe(true)
  })

  it('uses the light theme when the system is light and nothing was chosen', () => {
    stubSystem(false)
    startTheme()
    expect(isDark()).toBe(false)
  })

  it('follows the system when it changes while no override is set', () => {
    const system = stubSystem(false)
    startTheme()
    system.set(true)
    expect(isDark()).toBe(true)
  })

  it('lets a saved override beat the system, and keeps it across a reload', () => {
    stubSystem(true)
    const first = startTheme()
    first.choose('light')
    expect(isDark()).toBe(false)
    first.stop()

    startTheme()
    expect(isDark()).toBe(false)
  })

  it('ignores system changes while an override is set', () => {
    const system = stubSystem(false)
    startTheme().choose('light')
    system.set(true)
    expect(isDark()).toBe(false)
  })

  it('goes back to following the system when the override is cleared', () => {
    stubSystem(true)
    const theme = startTheme()
    theme.choose('light')
    theme.choose('system')
    expect(isDark()).toBe(true)
    expect(localStorage.getItem(themeStorageKey)).toBeNull()
  })

  it('treats an unreadable saved value as no override', () => {
    stubSystem(true)
    localStorage.setItem(themeStorageKey, 'sepia')
    startTheme()
    expect(isDark()).toBe(true)
  })
})

describe('AppThemeToggle', () => {
  it('offers System, Light and Dark, and applies the one picked', async () => {
    stubSystem(false)
    startTheme()
    const wrapper = mountApp(() => h(AppThemeToggle))
    await flushPromises()
    const radios = [...wrapper.root.querySelectorAll<HTMLElement>('[role="radio"]')]
    expect(radios.map((r) => r.closest('label')?.textContent?.trim())).toEqual(['System', 'Light', 'Dark'])
    expect(radios[0]?.getAttribute('aria-checked')).toBe('true')

    radios[2]?.click()
    await flushPromises()
    expect(isDark()).toBe(true)
    expect(radios[2]?.getAttribute('aria-checked')).toBe('true')
  })
})
