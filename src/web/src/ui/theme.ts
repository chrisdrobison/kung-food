import { ref } from 'vue'

export type ThemeChoice = 'system' | 'light' | 'dark'

export const themeStorageKey = 'kf-theme'

const choice = ref<ThemeChoice>('system')

function readSavedTheme(): ThemeChoice {
  try {
    const value = localStorage.getItem(themeStorageKey)
    return value === 'light' || value === 'dark' ? value : 'system'
  } catch {
    return 'system'
  }
}

let apply: ((next: ThemeChoice) => void) | undefined

export function useTheme() {
  return { choice, choose: (next: ThemeChoice) => apply?.(next) }
}

export function startTheme() {
  const system = window.matchMedia('(prefers-color-scheme: dark)')
  const root = document.documentElement

  const render = () => {
    const dark = choice.value === 'dark' || (choice.value === 'system' && system.matches)
    root.classList.toggle('dark', dark)
    root.style.colorScheme = dark ? 'dark' : 'light'
  }
  const choose = (next: ThemeChoice) => {
    choice.value = next
    try {
      if (next === 'system') localStorage.removeItem(themeStorageKey)
      else localStorage.setItem(themeStorageKey, next)
    } catch {
      // Storage can be blocked; the choice then lasts until the page closes.
    }
    render()
  }

  choice.value = readSavedTheme()
  system.addEventListener('change', render)
  apply = choose
  render()

  return {
    choose,
    stop() {
      system.removeEventListener('change', render)
      apply = undefined
    },
  }
}
