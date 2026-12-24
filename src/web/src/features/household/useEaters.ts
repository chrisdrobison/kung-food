import { reactive, ref } from 'vue'
import type { EaterDetail } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import { loadEaters } from './eatersSource'

const compareByName = (a: EaterDetail, b: EaterDetail) =>
  a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }) || a.id.localeCompare(b.id)

/** Sorts eaters as the server lists them: members first, then the rest by name. */
const sortMembersFirst = (eaters: EaterDetail[]) => [...eaters.filter((e) => e.hasLogin), ...eaters.filter((e) => !e.hasLogin).sort(compareByName)]

/** The one list of eaters on the account page, shared by everything that shows or changes them. */
export function useEaters() {
  const eaters = ref<EaterDetail[] | null>(null)
  const failure = ref<string | null>(null)
  /** Goes up each time the list is dropped, so a change made before knows not to put its answer back. */
  const epoch = ref(0)
  let turn = 0

  async function load() {
    const mine = ++turn
    try {
      const loaded = await loadEaters()
      if (mine !== turn) return
      eaters.value = loaded
      failure.value = null
    } catch (error) {
      if (mine === turn) failure.value = toFailure(error).message
    }
  }

  function reset() {
    turn++
    epoch.value++
    eaters.value = null
    failure.value = null
  }

  const put = (saved: EaterDetail) => {
    const held = eaters.value ?? []
    eaters.value = held.some((e) => e.id === saved.id) ? sortMembersFirst(held.map((e) => (e.id === saved.id ? saved : e))) : sortMembersFirst([...held, saved])
  }

  const drop = (id: string) => {
    eaters.value = (eaters.value ?? []).filter((e) => e.id !== id)
  }

  return reactive({ eaters, failure, epoch, load, reset, put, drop })
}

export type Roster = ReturnType<typeof useEaters>
