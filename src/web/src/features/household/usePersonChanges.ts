import { ApiProblem, type EaterDetail, type FoodExclusionKind } from '@/api'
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
  const tails = new Map<string, Promise<unknown>>()
  const answers = new Map<string, EaterDetail>()

  function queue<T>(id: string, job: () => Promise<T>): Promise<T> {
    const result = (tails.get(id) ?? Promise.resolve()).then(job)
    tails.set(
      id,
      result.catch(() => undefined),
    )
    return result
  }

  const findPerson = (id: string) => roster.eaters?.find((eater) => eater.id === id)

  async function reloadIfGone(error: unknown) {
    if (error instanceof ApiProblem && error.status === 404) await roster.load()
  }

  /** Answers whether anything was sent: `send` returns null when there is nothing to change. */
  function change(id: string, send: (person: EaterDetail, householdId: string) => Promise<EaterDetail> | null): Promise<boolean> {
    const held = findPerson(id)
    const householdId = household.householdId
    const epoch = roster.epoch
    if (!held || !householdId) return Promise.resolve(false)
    return queue(id, async () => {
      const current = epoch === roster.epoch ? findPerson(id) : (answers.get(id) ?? held)
      const sending = current && send(current, householdId)
      if (!sending) return false
      try {
        const saved = await sending
        answers.set(id, saved)
        if (epoch === roster.epoch) roster.put(saved)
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
    const epoch = roster.epoch
    if (!householdId) return Promise.resolve()
    return queue(id, async () => {
      try {
        await removePerson(householdId, id)
      } catch (error) {
        await reloadIfGone(error)
        throw error
      }
      await beforeDropping()
      if (epoch === roster.epoch) roster.drop(id)
    })
  }

  return { rename, changeFoods, remove }
}

export type PersonChanges = ReturnType<typeof usePersonChanges>
