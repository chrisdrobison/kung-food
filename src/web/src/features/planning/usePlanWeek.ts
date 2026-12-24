import { ref, type Ref } from 'vue'
import type { NewPlannedMeal, ProposalLockRequest, ProposalPreferenceRequest, ProposalNightRequest, ProposalPantryFirst, ProposalPickRequest, WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import { findAddedMeal } from './mealSwaps'
import * as source from './planningSource'
import { getMonday } from './weekDates'

/** One week's plan as the page shows it. Every change answers with the whole week, which replaces what is held. */
export function usePlanWeek(monday: Ref<string>) {
  const week = ref<WeekPlanDetail | null>(null)
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const problem = ref<string | null>(null)
  const fromCache = ref(false)
  const working = ref(false)
  let latest = 0
  let waiting = 0
  let tail: Promise<unknown> = Promise.resolve()

  async function load() {
    const mine = ++latest
    week.value = null
    status.value = 'loading'
    problem.value = null
    try {
      const read = await source.readWeek(monday.value)
      if (mine !== latest) return
      week.value = read.data
      fromCache.value = read.fromCache
      status.value = 'ready'
    } catch (error) {
      if (mine !== latest) return
      status.value = 'failed'
      problem.value = source.getFailureMessage(error)
    }
  }

  /** Reads the week again without clearing what is shown. */
  async function refresh() {
    const asked = monday.value
    try {
      const read = await source.readWeek(asked)
      if (asked !== monday.value) return
      week.value = read.data
      fromCache.value = read.fromCache
    } catch {
      // The week as it was stays; the next change or visit reads it again.
    }
  }

  /** Holds a week a change answered with, when it is the one shown. */
  function keepWeek(answer: WeekPlanDetail) {
    if (answer.week === monday.value) week.value = answer
  }

  /** Runs after every change asked for before it, so none is lost or overtaken. */
  function runInTurn<T>(run: () => Promise<T>): Promise<T> {
    waiting += 1
    working.value = true
    const result = tail.then(run).finally(() => {
      waiting -= 1
      working.value = waiting > 0
    })
    tail = result.catch(() => undefined)
    return result
  }

  /** Applies a change and answers with the week it gave, or null with the reason in `problem`. */
  const change = (action: () => Promise<WeekPlanDetail>) =>
    runInTurn(async () => {
      problem.value = null
      try {
        const answer = await action()
        keepWeek(answer)
        return answer
      } catch (error) {
        problem.value = source.getFailureMessage(error)
        return null
      }
    })

  /** Makes a change and answers with the meals it added, or null when it failed. */
  async function findAddedBy(action: () => Promise<WeekPlanDetail>) {
    let before: WeekPlanDetail | null = null
    const after = await change(() => {
      before = week.value
      return action()
    })
    return after ? { before: before as WeekPlanDetail | null, after } : null
  }

  /** Adds meals to the shopping list; returns what it did, or null with the reason in `problem`. */
  async function addWeekToShopping(mealIds: string[], leaveOutPantry: boolean, leftOut: string[]) {
    const done: { answer: WeekAddedToShoppingListDetail | null } = { answer: null }
    const asked = monday.value
    const kept = await change(async () => {
      done.answer = await source.addWeekToShopping(asked, mealIds, leaveOutPantry, leftOut)
      return done.answer.week
    })
    return kept ? done.answer : null
  }

  return {
    week,
    status,
    problem,
    fromCache,
    working,
    load,
    refresh,
    keepWeek,
    runInTurn,
    add: (meal: NewPlannedMeal) => change(() => source.addMeal(getMonday(meal.day), meal)),
    addAndFind: async (meal: NewPlannedMeal) => {
      const done = await findAddedBy(() => source.addMeal(getMonday(meal.day), meal))
      return done ? findAddedMeal(done.before, done.after) : null
    },
    place: (mealId: string, day: string, position: number) => change(() => source.placeMeal(getMonday(day), mealId, day, position)),
    remove: (mealId: string) => {
      const asked = monday.value
      return change(() => source.removeMeal(asked, mealId))
    },
    skip: (mealId: string, skipped: boolean, today: string) => {
      const asked = monday.value
      return change(() => source.skipMeal(asked, mealId, skipped, today))
    },
    addWeekToShopping,
    propose: (days: string[], today: string, without: string[], nights: ProposalNightRequest[], locked: ProposalLockRequest[], leftoversNights: number, preferences: ProposalPreferenceRequest[], pantryFirst: ProposalPantryFirst) =>
      source.proposeMeals(monday.value, days, today, without, nights, locked, leftoversNights, preferences, pantryFirst),
    readWishes: (days: string[], text: string) => source.readWishes(monday.value, days, text),
    /** Plans the picks of a proposal and answers with the meals added, or null. */
    acceptAndFind: async (picks: ProposalPickRequest[]) => {
      const asked = monday.value
      const done = await findAddedBy(() => source.acceptProposal(asked, picks))
      return done ? done.after.meals.filter((meal) => !done.before?.meals.some((held) => held.id === meal.id)) : null
    },
  }
}
