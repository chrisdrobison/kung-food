import { reactive, ref } from 'vue'
import type { EaterDetail } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import { loadEaters } from './eatersSource'

const byName = (a: EaterDetail, b: EaterDetail) =>
  a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }) || a.id.localeCompare(b.id)

/** Sorts eaters as the server lists them: members first, then the rest by name. */
const inOrder = (eaters: EaterDetail[]) => [...eaters.filter((e) => e.hasLogin), ...eaters.filter((e) => !e.hasLogin).sort(byName)]

/** The one list of eaters on the account page, shared by everything that shows or changes them. */
export function useEaters() {
  const eaters = ref<EaterDetail[] | null>(null)
  const failure = ref<string | null>(null)

  async function load() {
    try {
      eaters.value = await loadEaters()
      failure.value = null
    } catch (error) {
      failure.value = failureOf(error).message
    }
  }

  const put = (saved: EaterDetail) => {
    const held = eaters.value ?? []
    eaters.value = held.some((e) => e.id === saved.id) ? inOrder(held.map((e) => (e.id === saved.id ? saved : e))) : inOrder([...held, saved])
  }

  const drop = (id: string) => {
    eaters.value = (eaters.value ?? []).filter((e) => e.id !== id)
  }

  return reactive({ eaters, failure, load, put, drop })
}

export type Roster = ReturnType<typeof useEaters>
