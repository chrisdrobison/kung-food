import { reactive, ref } from 'vue'
import type { EaterSummary } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import { loadEaters } from './eatersSource'

const byName = (a: EaterSummary, b: EaterSummary) =>
  a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }) || a.id.localeCompare(b.id)

// The server lists members first, then eaters with no login by name; a change keeps that order without asking again.
const inOrder = (eaters: EaterSummary[]) => [...eaters.filter((e) => e.hasLogin), ...eaters.filter((e) => !e.hasLogin).sort(byName)]

/** The one list of eaters on the account page, shared by everything that shows or changes them. */
export function useEaters() {
  const eaters = ref<EaterSummary[] | null>(null)
  const failure = ref<string | null>(null)

  async function load() {
    try {
      eaters.value = await loadEaters()
      failure.value = null
    } catch (error) {
      failure.value = failureOf(error).message
    }
  }

  const put = (saved: EaterSummary) => {
    const held = eaters.value ?? []
    eaters.value = held.some((e) => e.id === saved.id) ? inOrder(held.map((e) => (e.id === saved.id ? saved : e))) : inOrder([...held, saved])
  }

  const drop = (id: string) => {
    eaters.value = (eaters.value ?? []).filter((e) => e.id !== id)
  }

  return reactive({ eaters, failure, load, put, drop })
}

export type Roster = ReturnType<typeof useEaters>
