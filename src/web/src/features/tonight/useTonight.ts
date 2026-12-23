import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import type { NewPlannedMeal, PlannedMealDetail, ProposedRecipeDetail, RecipeDetail, RecipePantryFitDetail, WeekPlanDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { onOfflineCleared } from '@/features/offline/offlineStore'
import { loadRecipeFit } from '@/features/pantry/pantrySource'
import { usePantry } from '@/features/pantry/usePantry'
import { findAllowedPlaces, getMealName } from '@/features/planning/plannedMeals'
import * as planning from '@/features/planning/planningSource'
import { getMonday } from '@/features/planning/weekDates'
import { loadRecipe, loadRecipeList, readKeptRecipeList, toFailure } from '@/features/recipe/recipeSource'
import { listPeople, type Person } from '@/features/recipe/verdicts'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { chooseDinner, findMealToAsk, listNextDays, listOtherMeals, listWeeksToRead } from './tonight'
import { useToday } from './useToday'

export const needsConnectionFirst = 'Tonight needs a connection the first time.'

interface Suggestion {
  day: string
  /** The planner's pick, then its alternates. */
  options: ProposedRecipeDetail[]
  at: number
}

/** What the Tonight page shows of the household, and the changes it makes. */
export function useTonight() {
  const online = useOnline()
  const household = useHouseholdStore()
  const pantry = usePantry()
  const shopping = useShoppingList()
  const toast = useAppToast()

  const weeks = shallowRef<Record<string, WeekPlanDetail>>({})
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const failure = ref<string | null>(null)
  const fromCache = ref(false)
  const working = ref(false)
  const problem = ref<string | null>(null)
  useErrorToast(problem)
  const recipe = shallowRef<RecipeDetail | null>(null)
  const fit = shallowRef<{ recipeId: string; detail: RecipePantryFitDetail } | null>(null)
  const suggestion = shallowRef<Suggestion | null>(null)
  const suggestedRecipe = shallowRef<RecipeDetail | null>(null)
  const noRecipes = ref(false)
  const people = shallowRef<Person[]>([])
  let latest = 0

  const today = useToday(() => void load())
  const offline = computed(() => !online.value || fromCache.value)
  const meals = computed(() => listWeeksToRead(today.value).flatMap((monday) => weeks.value[monday]?.meals ?? []))
  const currentWeek = computed(() => weeks.value[getMonday(today.value)])
  const eaters = computed(() => currentWeek.value?.eaters ?? [])
  const todaysMeals = computed(() => meals.value.filter((meal) => meal.day === today.value))
  const dinner = computed(() => chooseDinner(todaysMeals.value))
  const others = computed(() => listOtherMeals(todaysMeals.value, dinner.value))
  const nextDays = computed(() => listNextDays(today.value, meals.value))
  const mealToAsk = computed(() => findMealToAsk(meals.value, today.value))
  const dinnerRecipeId = computed(() => (dinner.value?.kind === 'Recipe' && !dinner.value.recipeGone ? (dinner.value.recipeId ?? null) : null))
  /** False only once tonight's recipe is read and has no steps. */
  const mayHaveSteps = computed(() => recipe.value?.id !== dinnerRecipeId.value || recipe.value!.stepGroups.some((group) => group.steps.length > 0))
  const dinnerFit = computed(() => (!offline.value && fit.value && fit.value.recipeId === dinnerRecipeId.value ? fit.value.detail : null))
  const suggested = computed(() => {
    const held = suggestion.value
    return !offline.value && held?.day === today.value ? (held.options[held.at] ?? null) : null
  })

  /** Reads tonight's recipe, which also keeps it for offline use, and what the pantry says of it. */
  async function readDinner() {
    const recipeId = dinnerRecipeId.value
    if (!recipeId) return
    void readFit()
    try {
      const loaded = await loadRecipe(recipeId)
      if (recipeId === dinnerRecipeId.value) recipe.value = loaded.data
    } catch {
      // Without it Start cooking stays, and cook mode says what is wrong.
    }
  }

  async function readFit() {
    const recipeId = dinnerRecipeId.value
    if (!recipeId || offline.value) return
    try {
      const detail = await loadRecipeFit(recipeId)
      if (recipeId === dinnerRecipeId.value) fit.value = { recipeId, detail }
    } catch {
      fit.value = null
    }
  }

  async function readSuggested() {
    const option = suggested.value
    if (!option) return
    try {
      const loaded = await loadRecipe(option.recipeId)
      if (option === suggested.value) suggestedRecipe.value = loaded.data
    } catch {
      // The dish is still named, without its picture and time.
    }
  }

  /** Asks the planner for tonight's dinner when the day has no meal, once a day. */
  async function suggest() {
    const day = today.value
    if (offline.value || todaysMeals.value.length > 0 || (suggestion.value?.day === day && suggestion.value.options.length > 0)) return
    const mine = latest
    try {
      const answer = await planning.proposeMeals(getMonday(day), [day], day, [], [], [], 0, [], 'some')
      const proposed = answer.days[0]
      const options = proposed?.pick ? [proposed.pick, ...proposed.alternates] : []
      const none = options.length === 0 && (await loadRecipeList()).data.length === 0
      if (mine !== latest) return
      noRecipes.value = none
      suggestion.value = { day, options, at: 0 }
      await readSuggested()
    } catch {
      // Choose a dinner is still there.
    }
  }

  async function readBeside() {
    if (online.value) void pantry.load()
    try {
      await household.resolve()
      await shopping.catchUpQuietly()
      people.value = listPeople((await readKeptRecipeList()) ?? [])
    } catch {
      // The sections that could not be read are left out.
    }
  }

  /** Reads everything again; what is shown stays until the answer is there. */
  async function load() {
    const mine = ++latest
    const day = today.value
    const mondays = listWeeksToRead(day)
    const current = mondays.indexOf(getMonday(day))
    if (!weeks.value[mondays[current]!]) status.value = 'loading'
    void readBeside()
    const answers = await Promise.allSettled(mondays.map((monday) => planning.readWeek(monday)))
    if (mine !== latest) return
    const answer = answers[current]!
    if (answer.status === 'rejected') {
      if (weeks.value[mondays[current]!]) return
      const read = toFailure(answer.reason)
      failure.value = read.kind === 'unreachable' ? needsConnectionFirst : read.message
      status.value = 'failed'
      return
    }
    const read = answers.flatMap((each, at) => (each.status === 'fulfilled' ? [[mondays[at]!, each.value.data] as const] : []))
    weeks.value = { ...weeks.value, ...Object.fromEntries(read) }
    fromCache.value = answer.value.fromCache
    status.value = 'ready'
    await Promise.all([readDinner(), suggest()])
  }

  function keepWeek(week: WeekPlanDetail) {
    weeks.value = { ...weeks.value, [week.week]: week }
  }

  function readAfterChange() {
    void readDinner()
    void suggest()
  }

  /** Makes one change at a time and takes the week it answers with; says whether it was kept. */
  async function change(run: () => Promise<WeekPlanDetail>) {
    if (working.value) return false
    working.value = true
    problem.value = null
    try {
      keepWeek(await run())
      readAfterChange()
      return true
    } catch (error) {
      problem.value = planning.getFailureMessage(error)
      return false
    } finally {
      working.value = false
    }
  }

  const add = (meal: NewPlannedMeal) => change(() => planning.addMeal(getMonday(meal.day), meal))

  const planSuggested = () => {
    const option = suggested.value
    const day = today.value
    return option ? change(() => planning.acceptProposal(getMonday(day), [{ day, recipeId: option.recipeId }])) : Promise.resolve(false)
  }

  function suggestAnother() {
    const held = suggestion.value
    if (!held) return
    suggestion.value = { ...held, at: (held.at + 1) % held.options.length }
    void readSuggested()
  }

  const findAdded = (before: WeekPlanDetail | undefined, after: WeekPlanDetail) => after.meals.find((meal) => !before?.meals.some((held) => held.id === meal.id))!

  /** Adds `meal` where `old` is, then removes `old`. Answers with the meal added, or with why nothing or only part of it was done. */
  async function replaceMeal(old: PlannedMealDetail, meal: NewPlannedMeal) {
    const monday = getMonday(old.day)
    const before = weeks.value[monday]
    let week: WeekPlanDetail
    try {
      week = await planning.addMeal(monday, meal)
    } catch (error) {
      return { added: null, failed: planning.getFailureMessage(error) }
    }
    const added = findAdded(before, week)
    try {
      if (week.meals.filter((other) => other.day === old.day).length > 2) {
        const allowed = findAllowedPlaces(added, week.meals, old.day)
        const place = allowed.includes(Number(old.position)) ? Number(old.position) : allowed[0]
        if (place !== undefined) week = await planning.placeMeal(monday, added.id, old.day, place)
      }
      week = await planning.removeMeal(monday, old.id)
      keepWeek(week)
    } catch {
      await load()
      return { added, failed: `Both ${getMealName(added)} and ${getMealName(old)} are planned.` }
    }
    readAfterChange()
    return { added: week.meals.find((other) => other.id === added.id) ?? added, failed: null }
  }

  /** A meal as `old` was, to add again. */
  const copyMeal = (old: PlannedMealDetail): NewPlannedMeal => ({
    day: old.day,
    kind: old.kind,
    ...(old.eaterIds.length > 0 ? { eaterIds: old.eaterIds } : {}),
    ...(old.note ? { note: old.note } : {}),
    ...(old.kind === 'Recipe' ? { recipeId: old.recipeId, scale: old.scale } : {}),
    ...(old.kind === 'Leftovers' ? { leftoversOf: old.leftoversOf } : {}),
  })

  async function undoSwap(old: PlannedMealDetail, added: PlannedMealDetail) {
    working.value = true
    try {
      const { added: back, failed } = await replaceMeal(added, copyMeal(old))
      if (failed || old.outcome.kind !== 'Skipped') return failed
      try {
        keepWeek(await planning.skipMeal(getMonday(old.day), back!.id, true, today.value))
        return null
      } catch {
        return `${getMealName(old)} is planned again, but not marked as not cooked.`
      }
    } finally {
      working.value = false
    }
  }

  /** Puts the chosen meal in the old one's place for the same people; says whether it was added. */
  async function swap(old: PlannedMealDetail, chosen: NewPlannedMeal) {
    if (working.value) return false
    working.value = true
    problem.value = null
    const meal = { ...chosen, day: old.day, ...(old.eaterIds.length > 0 ? { eaterIds: old.eaterIds } : {}) }
    const { added, failed } = await replaceMeal(old, meal)
    working.value = false
    if (failed) problem.value = failed
    if (!added || failed) return !!added
    const words = `${getMealName(added)} is planned instead of ${getMealName(old)}.`
    // A removed meal takes its leftovers with it, and a deleted recipe cannot be planned again.
    if ((old.leftoverIds?.length ?? 0) > 0 || old.recipeGone) toast.say(words)
    else toast.offerUndo(words, () => undoSwap(old, added))
    return true
  }

  /** Answers that a meal was not cooked, with an Undo that asks again. */
  async function skip(meal: PlannedMealDetail) {
    const monday = getMonday(meal.day)
    const day = today.value
    const kept = await change(() => planning.skipMeal(monday, meal.id, true, day))
    if (kept)
      toast.offerUndo(`${getMealName(meal)}: not cooked.`, async () => {
        try {
          keepWeek(await planning.skipMeal(monday, meal.id, false, day))
          readAfterChange()
          return null
        } catch (error) {
          return planning.getFailureMessage(error)
        }
      })
    return kept
  }

  function forgetHeld() {
    latest += 1
    weeks.value = {}
    status.value = 'loading'
    failure.value = null
    fromCache.value = false
    recipe.value = null
    fit.value = null
    suggestion.value = null
    suggestedRecipe.value = null
    noRecipes.value = false
    people.value = []
  }

  watch(today, () => void load())
  watch(online, (now) => now && void load())
  watch(
    () => pantry.pantry.value?.version,
    (_, before) => {
      if (before !== undefined) void readFit()
    },
  )

  const stops: (() => unknown)[] = [
    onHouseholdChanged(() => {
      forgetHeld()
      void load()
    }),
    onOfflineCleared(forgetHeld),
  ]
  onMounted(() => {
    stops.push(pantry.follow(), shopping.follow())
    void load()
  })
  onBeforeUnmount(() => stops.forEach((stop) => stop()))

  return {
    today,
    status,
    failure,
    offline,
    working,
    currentWeek,
    weeks,
    eaters,
    people,
    dinner,
    others,
    nextDays,
    mealToAsk,
    mayHaveSteps,
    dinnerFit,
    suggested,
    suggestedRecipe,
    noRecipes,
    pantry: pantry.pantry,
    shoppingList: shopping.list,
    load,
    add,
    swap,
    skip,
    planSuggested,
    suggestAnother,
  }
}
