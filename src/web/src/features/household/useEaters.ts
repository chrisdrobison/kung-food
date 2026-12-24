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
  let turn = 0
  let reading: Promise<void> | null = null

  /** Reads the list; a read overtaken by a newer one answers once the newer one has. */
  function load(): Promise<void> {
    const mine = ++turn
    const read: Promise<void> = loadEaters().then(
      (loaded) => {
        if (mine !== turn) return reading ?? undefined
        reading = null
        eaters.value = loaded
        failure.value = null
      },
      (error) => {
        if (mine !== turn) return reading ?? undefined
        reading = null
        failure.value = toFailure(error).message
      },
    )
    reading = read
    return read
  }

  function reset() {
    turn++
    reading = null
    eaters.value = null
    failure.value = null
  }

  /** Makes a change to the held list, reading again when there is none or an older read is on its way. */
  async function apply(change: (held: EaterDetail[]) => EaterDetail[]) {
    const held = eaters.value
    if (held) eaters.value = change(held)
    if (!held || reading) await load()
  }

  const put = (saved: EaterDetail) =>
    apply((held) => sortMembersFirst(held.some((e) => e.id === saved.id) ? held.map((e) => (e.id === saved.id ? saved : e)) : [...held, saved]))

  const drop = (id: string) => apply((held) => held.filter((e) => e.id !== id))

  return reactive({ eaters, failure, load, reset, put, drop })
}

export type Roster = ReturnType<typeof useEaters>
