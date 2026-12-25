import { ApiProblem, type EaterDetail, type FoodExclusionKind } from '@/api'
import { createKeyedQueue } from './createKeyedQueue'
import { saveEaterFoods } from './eaterFoodsSource'
import { removePerson, renamePerson } from './eatersSource'
import type { Roster } from './useEaters'
import { useHouseholdStore } from './useHouseholdStore'

export interface KeptFood {
  food: string
  kind: FoodExclusionKind
}

/** Sends the changes to each person one after another, each made from the newest answer about them. */
export function usePersonChanges(roster: Roster) {
  const household = useHouseholdStore()
  const queue = createKeyedQueue()
  const answers = new Map<string, EaterDetail>()

  const findPerson = (id: string) => roster.eaters?.find((eater) => eater.id === id)

  const isOpen = (householdId: string) => household.householdId === householdId

  async function reloadIfGone(error: unknown) {
    if (error instanceof ApiProblem && error.status === 404) await roster.load()
  }

  /** Answers whether anything was sent: `send` returns null when there is nothing to change. */
  function change(id: string, send: (person: EaterDetail, householdId: string) => Promise<EaterDetail> | null): Promise<boolean> {
    const held = findPerson(id)
    const householdId = household.householdId
    if (!held || !householdId) return Promise.resolve(false)
    return queue(id, async () => {
      const current = isOpen(householdId) && roster.eaters ? findPerson(id) : (answers.get(id) ?? held)
      const sending = current && send(current, householdId)
      if (!sending) return false
      try {
        const saved = await sending
        answers.set(id, saved)
        if (isOpen(householdId)) void roster.put(saved)
        return true
      } catch (error) {
        await reloadIfGone(error)
        throw error
      }
    })
  }

  const rename = (id: string, name: string) =>
    change(id, (person, householdId) => (person.name === name ? null : renamePerson(householdId, person, name)))

  const changeFoods = (id: string, edit: (foods: KeptFood[]) => KeptFood[] | null) =>
    change(id, (person, householdId) => {
      const next = edit(person.foods.map(({ food, kind }) => ({ food, kind })))
      return next && saveEaterFoods(householdId, id, next)
    })

  /** Removes a person, running `beforeDropping` while they are still listed. */
  function remove(id: string, beforeDropping: () => Promise<void>) {
    const householdId = household.householdId
    if (!householdId) return Promise.resolve()
    return queue(id, async () => {
      try {
        await removePerson(householdId, id)
      } catch (error) {
        await reloadIfGone(error)
        throw error
      }
      await beforeDropping()
      if (isOpen(householdId)) void roster.drop(id)
    })
  }

  return { rename, changeFoods, remove }
}

export type PersonChanges = ReturnType<typeof usePersonChanges>
