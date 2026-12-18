import { ref, type Ref } from 'vue'
import type { NewPlannedMeal, ProposalLockRequest, ProposalPreferenceRequest, ProposalNightRequest, ProposalPantryFirst, ProposalPickRequest, WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import * as source from './planningSource'

/** One week's plan as the page shows it. Every change answers with the whole week, which replaces what is held. */
export function usePlanWeek(monday: Ref<string>) {
  const week = ref<WeekPlanDetail | null>(null)
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const problem = ref<string | null>(null)
  const working = ref(false)
  let latest = 0
  let pending: AbortController | undefined

  async function load() {
    pending?.abort()
    const mine = ++latest
    pending = new AbortController()
    week.value = null
    status.value = 'loading'
    problem.value = null
    try {
      const read = await source.loadWeek(monday.value, pending.signal)
      if (mine !== latest) return
      week.value = read
      status.value = 'ready'
    } catch (error) {
      if (mine !== latest) return
      status.value = 'failed'
      problem.value = source.failureMessage(error)
    }
  }

  // Reads the week again without clearing it, so a row that was just answered shows its new state in place.
  async function refresh() {
    const asked = monday.value
    try {
      const read = await source.loadWeek(asked)
      if (asked === monday.value) week.value = read
    } catch {
      // The week as it was stays; the next change or visit reads it again.
    }
  }

  // Whether the change was kept; a refusal or a lost connection is told in `problem` and the week stays as it was.
  async function change(action: (asked: string) => Promise<WeekPlanDetail>) {
    if (working.value) return false
    const asked = monday.value
    working.value = true
    problem.value = null
    try {
      const answer = await action(asked)
      if (asked === monday.value) week.value = answer
      return true
    } catch (error) {
      problem.value = source.failureMessage(error)
      return false
    } finally {
      working.value = false
    }
  }

  // What adding the week to the shopping list did, or null when it did not go through (the reason is in `problem`).
  async function shop(mealIds: string[], leaveOutPantry: boolean) {
    const done: { answer: WeekAddedToShoppingListDetail | null } = { answer: null }
    const kept = await change(async (asked) => {
      done.answer = await source.addWeekToShopping(asked, mealIds, leaveOutPantry)
      return done.answer.week
    })
    return kept ? done.answer : null
  }

  return {
    week,
    status,
    problem,
    working,
    load,
    refresh,
    add: (meal: NewPlannedMeal) => change((asked) => source.addMeal(asked, meal)),
    edit: (mealId: string, changes: Parameters<typeof source.changeMeal>[2]) => change((asked) => source.changeMeal(asked, mealId, changes)),
    place: (mealId: string, day: string, position: number) => change((asked) => source.placeMeal(asked, mealId, day, position)),
    remove: (mealId: string) => change((asked) => source.removeMeal(asked, mealId)),
    skip: (mealId: string, skipped: boolean, today: string) => change((asked) => source.skipMeal(asked, mealId, skipped, today)),
    shop,
    propose: (days: string[], today: string, without: string[], nights: ProposalNightRequest[], locked: ProposalLockRequest[], leftoversNights: number, preferences: ProposalPreferenceRequest[], pantryFirst: ProposalPantryFirst) =>
      source.proposeMeals(monday.value, days, today, without, nights, locked, leftoversNights, preferences, pantryFirst),
    readWishes: (days: string[], text: string) => source.readWishes(monday.value, days, text),
    accept: (picks: ProposalPickRequest[]) => change((asked) => source.acceptProposal(asked, picks)),
  }
}
