<script setup lang="ts">
import { computed, nextTick, onMounted, ref, shallowRef, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { NewPlannedMeal, PlannedMealDetail, ProposalPickRequest, RecipeFoodConflictDetail, RecipeListItem, WeekPlanDetail } from '@/api'
import CalendarFeedDialog from '@/features/calendar/CalendarFeedDialog.vue'
import CookLogDialog from '@/features/cookLog/CookLogDialog.vue'
import { formatScaleText } from '@/features/cookLog/cookLog'
import { useOnline } from '@/shared/useOnline'
import { useRecipeFits } from '@/features/pantry/useRecipeFits'
import LeftoversGoDialog from '@/features/planning/LeftoversGoDialog.vue'
import { createMealSwaps } from '@/features/planning/mealSwaps'
import PlanAddPanel from '@/features/planning/PlanAddPanel.vue'
import PlanDay from '@/features/planning/PlanDay.vue'
import PlanDinnerPanel from '@/features/planning/PlanDinnerPanel.vue'
import PlanHeld from '@/features/planning/PlanHeld.vue'
import PlanLeftoversDialog from '@/features/planning/PlanLeftoversDialog.vue'
import PlanMoveDialog from '@/features/planning/PlanMoveDialog.vue'
import PlanShelf from '@/features/planning/PlanShelf.vue'
import PlanShoppingColumn from '@/features/planning/PlanShoppingColumn.vue'
import PlanShoppingPanel from '@/features/planning/PlanShoppingPanel.vue'
import PlanSuggestPanel from '@/features/planning/PlanSuggestPanel.vue'
import { findAllowedPlaces, getMealName, offlineNoteId, shopNoteId, getShopDisabledReason, suggestNoteId, getSuggestDisabledReason, countAwaitingMeals, formatWaitingWords, compareByPlace } from '@/features/planning/plannedMeals'
import * as planning from '@/features/planning/planningSource'
import { listShelf, type ShelfChip } from '@/features/planning/planShelf'
import { listShortWarnings } from '@/features/planning/shortWarnings'
import { useMealDraft, type MealChanges } from '@/features/planning/useMealDraft'
import { usePlacing } from '@/features/planning/usePlacing'
import { usePlanWeek } from '@/features/planning/usePlanWeek'
import { useWeekShopping } from '@/features/planning/useWeekShopping'
import { formatAddsWords, formatPutOnWords } from '@/features/planning/weekShopping'
import { addDays, formatDayInWords, formatWeekdayNumber, isDate, isMonday, getTodayDate, getMonday, listWeekDays, formatWeekInWords } from '@/shared/weekDates'
import { loadRecipe } from '@/features/recipe/recipeSource'
import { useRecipeList } from '@/features/recipe/useRecipes'
import { chooseToneAfter, listPeople } from '@/features/recipe/verdicts/verdicts'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import AppIcon from '@/ui/AppIcon.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'

const route = useRoute()
const router = useRouter()
const online = useOnline()
const toast = useAppToast()

const asked = computed(() => {
  const week = route.params.week
  return typeof week === 'string' ? week : undefined
})
const today = ref(getTodayDate())
const monday = computed(() => {
  if (asked.value === undefined || !isDate(asked.value)) return getMonday(today.value)
  return getMonday(asked.value)
})
const thisWeek = computed(() => getMonday(today.value))
const days = computed(() => listWeekDays(monday.value))

const plan = usePlanWeek(monday)
const { week, status, problem, fromCache, load, refresh } = plan
useErrorToast(() => (status.value === 'ready' ? problem.value : null))
const offline = computed(() => !online.value || fromCache.value)
const roomy = useMediaQuery('(min-width: 40rem)')
const coarse = useMediaQuery('(pointer: coarse)')
const mouse = useMediaQuery('(hover: hover) and (pointer: fine)')
const wide = useMediaQuery('(min-width: 80rem)')
const shopping = useShoppingList()
const shopOpen = ref(false)
/** How many times the shopping panel was opened for the week shown. It stays mounted when closed, so focus returns once the page is drawn. */
const shopOpenings = ref(0)
const feedOpen = ref(false)
const heading = ref<HTMLElement | null>(null)
const root = ref<HTMLElement | null>(null)

const listMealsOn = (day: string) => (week.value?.meals ?? []).filter((meal) => meal.day === day).sort(compareByPlace)
const findMeal = (id: string | null) => week.value?.meals.find((meal) => meal.id === id) ?? null

const findDayElement = (day: string) => root.value?.querySelector<HTMLElement>(`[data-plan-day][data-date="${day}"]`)
const findMealButton = (id: string) => root.value?.querySelector<HTMLElement>(`[data-meal-id="${id}"] [data-meal-button]`)
const findAddButton = (day: string) => findDayElement(day)?.querySelector<HTMLElement>('[data-plan-add]')

async function focusAdd(day: string) {
  await nextTick()
  findAddButton(day)?.focus()
}

async function focusMeal(id: string) {
  await nextTick()
  findMealButton(id)?.focus()
}

const readHeldWeek = (date: string) => (week.value?.week === date ? week.value : planning.loadWeek(date))
const swaps = createMealSwaps({ readHeld: readHeldWeek, keepWeek: plan.keepWeek, reload: refresh, readToday: () => today.value })

/** Makes a change that takes something back, in its turn; answers with why it could not. */
const takeBack = (action: () => Promise<WeekPlanDetail>) => () =>
  plan.runInTurn(async () => {
    try {
      plan.keepWeek(await action())
      return null
    } catch (error) {
      return planning.getFailureMessage(error)
    }
  })

// The recipes of the shelf, and of the pictures and verdicts beside the week.
const recipeList = useRecipeList()
const recipes = computed(() => recipeList.data.value ?? [])
const { fits } = useRecipeFits(ref(true))
const people = computed(() => listPeople(recipes.value))
const chooseTone = (eaterId: string) => chooseToneAfter(people.value, (week.value?.eaters ?? []).map((eater) => eater.id), eaterId)

/** Plans a meal, with an Undo that removes it; answers with the meal, or null when it was not kept. */
async function addWithUndo(meal: NewPlannedMeal) {
  problem.value = null
  const added = await plan.addAndFind(meal)
  if (!added) return null
  toast.offerUndo(
    `${getMealName(added)} is planned for ${formatWeekdayNumber(meal.day)}.`,
    takeBack(() => planning.removeMeal(getMonday(meal.day), added.id)),
  )
  return added
}

async function addRecipe(recipe: RecipeListItem, day: string) {
  const added = await addWithUndo({ day, kind: 'Recipe', recipeId: recipe.id })
  if (added) await focusMeal(added.id)
}

const swapAsked = shallowRef<{ recipe: RecipeListItem; old: PlannedMealDetail } | null>(null)

/** Puts the recipe where the meal is, for the same people. */
async function swapMeal(recipe: RecipeListItem, old: PlannedMealDetail) {
  swapAsked.value = null
  problem.value = null
  const meal: NewPlannedMeal = { day: old.day, kind: 'Recipe', recipeId: recipe.id, ...(old.eaterIds.length > 0 ? { eaterIds: old.eaterIds } : {}) }
  const { added, failed } = await plan.runInTurn(() => swaps.replaceMeal(old, meal))
  if (failed) problem.value = failed
  if (!added || failed) return
  const words = `${recipe.title} is planned instead of ${getMealName(old)}.`
  // A removed meal takes its leftovers with it, and a deleted recipe cannot be planned again.
  if ((old.leftoverIds?.length ?? 0) > 0 || old.recipeGone) toast.say(words)
  else toast.offerUndo(words, () => plan.runInTurn(() => swaps.undoSwap(old, added)))
  await focusMeal(added.id)
}

async function moveMeal(meal: PlannedMealDetail, day: string) {
  problem.value = null
  const position = Math.max(...findAllowedPlaces(meal, week.value?.meals ?? [], day))
  if (!(await plan.place(meal.id, day, position))) return
  toast.offerUndo(
    `${getMealName(meal)} moved to ${formatWeekdayNumber(day)}.`,
    takeBack(() => planning.placeMeal(getMonday(meal.day), meal.id, meal.day, Number(meal.position))),
  )
  await focusMeal(meal.id)
}

const placing = usePlacing({
  meals: () => week.value?.meals ?? [],
  today: () => today.value,
  add: addRecipe,
  swap: (recipe, old) => {
    if ((old.leftoverIds?.length ?? 0) > 0) swapAsked.value = { recipe, old }
    else void swapMeal(recipe, old)
  },
  move: moveMeal,
})

const listLeftoverDays = (meal: PlannedMealDetail) =>
  (week.value?.meals ?? [])
    .filter((other) => other.leftoversOf === meal.id)
    .sort(compareByPlace)
    .map((other) => formatDayInWords(other.day))

/** Holds the card pressed; from the keyboard, focus goes on to the first place it can be put. */
async function pressCard(recipe: RecipeListItem, byKeyboard: boolean) {
  placing.toggle(recipe)
  if (!byKeyboard || !placing.held) return
  await nextTick()
  const place = findDayElement(days.value.includes(today.value) ? today.value : monday.value)
  const first = place?.querySelector<HTMLElement>('[data-meal-button]') ?? place?.querySelector<HTMLElement>('[data-plan-add]')
  first?.focus()
}

const heldConflicts = shallowRef<readonly RecipeFoodConflictDetail[]>([])
watch(
  () => placing.held?.id,
  async (recipeId) => {
    heldConflicts.value = []
    if (!recipeId) return
    try {
      const loaded = await loadRecipe(recipeId)
      if (placing.held?.id === recipeId) heldConflicts.value = loaded.data.foodConflicts ?? []
    } catch {
      // Without them the plan still marks a meal once it is there.
    }
  },
)
const announcement = computed(() => {
  const recipe = placing.held
  if (!recipe) return ''
  const words = roomy.value ? `Drop ${recipe.title} on a day, or click one.` : `Where should ${recipe.title} go?`
  return [words, ...listShortWarnings(heldConflicts.value).map((warning) => `${warning.allergy ? 'Allergy. ' : ''}${warning.text}.`)].join(' ')
})

const chip = ref<ShelfChip>('all')
const planned = computed(() => new Set((week.value?.meals ?? []).flatMap((meal) => (meal.recipeId ? [meal.recipeId] : []))))
const shelf = computed(() => listShelf(recipes.value, planned.value, fits.value, chip.value))
const over = computed(() => !!week.value && getSuggestDisabledReason(week.value, today.value) !== null)
const shelfShown = computed(() => status.value === 'ready' && !offline.value && !over.value && recipeList.status.value === 'ready')

// One panel at a time: the meal's, Suggest a dinner, Add a meal or the shopping.
const adding = ref<string | null>(null)
/** The day last added to, which the panel's closing sends focus back to. */
let addedTo = ''
const shownId = ref<string | null>(null)
const dinnerOpen = ref(false)
const shownDay = ref('')
const shownMeal = computed(() => findMeal(shownId.value))
const openMeal = computed(() => (dinnerOpen.value ? shownMeal.value : null))
const suggestShown = ref(false)
const suggestOpen = ref(false)

/** Saves who eats, how much and the note of a meal; a failure is told and answers null. */
function saveMeal(mealId: string, date: string, changes: MealChanges) {
  return plan.runInTurn(async () => {
    try {
      const answer = await planning.changeMeal(date, mealId, changes)
      plan.keepWeek(answer)
      return answer.meals.find((meal) => meal.id === mealId) ?? null
    } catch (error) {
      toast.fail(planning.getFailureMessage(error))
      return null
    }
  })
}
const draft = useMealDraft(() => shownMeal.value, saveMeal)
watch(dinnerOpen, (now) => !now && void draft.flush())

function openDinner(meal: PlannedMealDetail) {
  adding.value = null
  suggestOpen.value = false
  shownId.value = meal.id
  shownDay.value = meal.day
  shopOpen.value = false
  dinnerOpen.value = true
}

function openAdd(day: string) {
  dinnerOpen.value = false
  suggestOpen.value = false
  shopOpen.value = false
  problem.value = null
  addedTo = day
  adding.value = day
}

function openSuggest() {
  adding.value = null
  dinnerOpen.value = false
  shopOpen.value = false
  problem.value = null
  suggestShown.value = true
  suggestOpen.value = true
}

watch(shownMeal, (meal) => {
  if (meal) shownDay.value = meal.day
  else dinnerOpen.value = false
})

const focusAfterDinner = () => (shownId.value ? findMealButton(shownId.value) : null) ?? findAddButton(shownDay.value)
const focusAfterAdd = () => {
  const button = findAddButton(addedTo)
  return button?.matches(':disabled') ? heading.value : button
}
const focusAfterSuggest = () => root.value?.querySelector<HTMLElement>('[data-plan-suggest]')

const recording = shallowRef<PlannedMealDetail | null>(null)

function recordMeal(meal: PlannedMealDetail) {
  shownId.value = meal.id
  shownDay.value = meal.day
  adding.value = null
  dinnerOpen.value = false
  recording.value = meal
}

async function skipRecorded() {
  return !!(await plan.skip(recording.value!.id, true, today.value))
}

const moving = shallowRef<PlannedMealDetail | null>(null)
const leftoversSource = shallowRef<PlannedMealDetail | null>(null)
const removing = shallowRef<PlannedMealDetail | null>(null)

async function startMove(meal: PlannedMealDetail) {
  void draft.flush()
  problem.value = null
  moving.value = meal
}

function startLeftovers(meal: PlannedMealDetail) {
  void draft.flush()
  problem.value = null
  leftoversSource.value = meal
}

function askToRemove(meal: PlannedMealDetail) {
  if ((meal.leftoverIds?.length ?? 0) > 0) removing.value = meal
  else void removeMeal(meal)
}

/** Removes the meal, with an Undo unless it was cooked, leftovers went with it or its recipe is deleted. */
async function removeMeal(asked: PlannedMealDetail) {
  removing.value = null
  await draft.flush()
  const meal = findMeal(asked.id) ?? asked
  problem.value = null
  if (!(await plan.remove(meal.id))) return
  dinnerOpen.value = false
  await focusAdd(meal.day)
  const words = `${getMealName(meal)} is removed.`
  if ((meal.leftoverIds?.length ?? 0) > 0 || meal.recipeGone || meal.outcome.kind === 'Cooked') toast.say(words)
  else toast.offerUndo(words, () => plan.runInTurn(() => swaps.restoreMeal(meal)))
}

async function addMeal(meal: NewPlannedMeal) {
  const kept = await plan.add(meal)
  if (kept) await focusAdd(meal.day)
  return !!kept
}

async function addChosen(meal: NewPlannedMeal) {
  const added = await addWithUndo(meal)
  if (added && (adding.value ?? meal.day) === meal.day) await focusAdd(meal.day)
  return !!added
}

/** Plans what the Suggest panel chose, with an Undo that removes it. */
async function addPicks(picks: ProposalPickRequest[], words: string) {
  problem.value = null
  const added = await plan.acceptAndFind(picks)
  if (!added) return false
  const date = monday.value
  toast.offerUndo(words, async () => {
    // A removed meal takes its leftovers with it.
    for (const meal of added.filter((each) => each.kind !== 'Leftovers')) {
      const failed = await takeBack(() => planning.removeMeal(date, meal.id))()
      if (failed) return failed
    }
    return null
  })
  return true
}

/** Adds meals to shopping and reloads the held shopping list. */
async function shopWeek(mealIds: string[], leaveOutPantry: boolean, leftOut: string[]) {
  const answer = await plan.addWeekToShopping(mealIds, leaveOutPantry, leftOut)
  if (answer && shopping.list.value) void shopping.refresh()
  return answer
}

const weekShopping = useWeekShopping({
  week: () => (status.value === 'ready' ? week.value : null),
  today: () => today.value,
  offline: () => offline.value,
  changing: () => plan.working.value,
  heldId: () => placing.held?.id ?? null,
})
const { list: shownList, count: toBuyCount, marked } = weekShopping
const addsWords = computed(() => (weekShopping.adds.value === null ? null : formatAddsWords(weekShopping.adds.value)))
const putOnWords = computed(() => (weekShopping.toPutOn.value > 0 ? formatPutOnWords(weekShopping.toPutOn.value) : null))
const strip = computed(() => (shownList.value ? { line: addsWords.value ?? putOnWords.value, count: toBuyCount.value } : null))
const columnShown = computed(() => wide.value && status.value === 'ready' && !dinnerOpen.value && !suggestOpen.value && !shopOpen.value && !adding.value)

/** What opened the shopping panel, for focus to go back to. */
let shopFrom: 'header' | 'column' | 'row' | 'menu' = 'header'

function openShop(from: typeof shopFrom) {
  shopFrom = from
  adding.value = null
  dinnerOpen.value = false
  suggestOpen.value = false
  problem.value = null
  shopOpenings.value += 1
  shopOpen.value = true
}

// The menu's button is what had focus, which the panel goes back to by itself.
function focusAfterShop() {
  if (shopFrom === 'menu') return null
  return root.value?.querySelector<HTMLElement>(`[data-plan-shop-from="${shopFrom}"]`) ?? heading.value
}

// A week that is not a Monday, or not a date, is the week of that date, or the current one.
watch(
  [asked, monday],
  () => {
    if (asked.value !== undefined && (!isDate(asked.value) || !isMonday(asked.value)))
      void router.replace({ name: 'plan', params: { week: monday.value } })
  },
  { immediate: true },
)

// The week before the current one, read only to count the meals still waiting for an answer there.
const previous = ref<WeekPlanDetail | null>(null)
const previousMonday = computed(() => addDays(thisWeek.value, -7))
const waiting = computed(() => (monday.value === thisWeek.value ? countAwaitingMeals(previous.value, today.value) : 0))

async function loadPrevious() {
  previous.value = null
  if (monday.value !== thisWeek.value || !online.value) return
  const asked = monday.value
  try {
    const read = await planning.loadWeek(previousMonday.value)
    if (asked === monday.value) previous.value = read
  } catch {
    // Without it there is no banner.
  }
}

watch(monday, () => {
  adding.value = null
  dinnerOpen.value = false
  suggestOpen.value = false
  suggestShown.value = false
  shopOpen.value = false
  shopOpenings.value = 0
  void load()
  void loadPrevious()
})
watch(offline, (now) => now && placing.letGo())
watch(online, (now) => {
  if (!now) return
  if (status.value === 'ready') void refresh()
  else void load()
  void loadPrevious()
  void recipeList.reload()
})
onMounted(() => {
  today.value = getTodayDate()
  void load()
  void loadPrevious()
})

const go = (target: string) => router.push({ name: 'plan', params: { week: target } })

async function goToThisWeek() {
  await go(thisWeek.value)
  await nextTick()
  heading.value?.focus()
}

const suggestWhy = computed(() => (week.value && !offline.value ? getSuggestDisabledReason(week.value, today.value) : null))
const shopWhy = computed(() => (week.value && !offline.value ? getShopDisabledReason(week.value) : null))
const suggestOff = computed(() => offline.value || suggestWhy.value !== null)
const shopDescribedBy = computed(() => (offline.value ? offlineNoteId : shopWhy.value ? shopNoteId : undefined))
const suggestDescribedBy = computed(() => (offline.value ? offlineNoteId : suggestWhy.value ? suggestNoteId : undefined))

const menuItems = computed<MenuItem[]>(() => {
  const items: MenuItem[] = []
  if (!roomy.value) {
    if (week.value)
      items.push({ label: 'Add to shopping', icon: 'lucide:shopping-cart', disabled: offline.value || shopWhy.value !== null, data: { 'data-plan-shop': '' }, onSelect: () => openShop('menu') })
    if (monday.value !== thisWeek.value) items.push({ label: 'This week', icon: 'lucide:calendar-days', data: { 'data-plan-this-week': '' }, onSelect: () => void goToThisWeek() })
  }
  items.push({ label: 'Menus', icon: 'lucide:utensils-crossed', to: '/menus', data: { 'data-plan-menus': '' } })
  items.push({ label: 'Calendar feed', icon: 'lucide:calendar-days', data: { 'data-plan-calendar': '' }, onSelect: () => (feedOpen.value = true) })
  return items
})
</script>

<template>
  <div
    ref="root"
    class="flex min-h-[calc(100dvh-var(--kf-tabs-height,calc(5rem+env(safe-area-inset-bottom))))] max-lg:mb-[calc(var(--kf-tabs-height,calc(5rem+env(safe-area-inset-bottom)))-5rem-env(safe-area-inset-bottom))] lg:min-h-dvh"
    data-plan-page
  >
    <div class="flex min-w-0 flex-1 flex-col">
      <div class="space-y-3 p-4 md:p-6">
        <div class="flex flex-wrap items-center justify-between gap-x-3 gap-y-2">
          <div class="flex min-w-0 flex-wrap items-center gap-x-1" data-plan-week :data-week="monday">
            <h1
              ref="heading"
              tabindex="-1"
              class="mr-1 font-heading text-[1.75rem] leading-tight font-extrabold tracking-[-0.025em] outline-none lg:text-[2rem] xl:text-[2.625rem]"
              data-plan-week-title
            >
              <span class="sr-only">Plan, </span>{{ formatWeekInWords(monday, today, !roomy) }}
            </h1>
            <span class="flex items-center">
              <AppIconButton icon="lucide:chevron-left" label="Previous week" data-plan-prev @click="go(addDays(monday, -7))" />
              <AppIconButton icon="lucide:chevron-right" label="Next week" data-plan-next @click="go(addDays(monday, 7))" />
            </span>
            <AppButton v-if="roomy && monday !== thisWeek" variant="quiet" label="This week" data-plan-this-week @click="goToThisWeek" />
          </div>
          <div class="flex shrink-0 items-center gap-2" data-plan-actions>
            <template v-if="week && status === 'ready'">
              <AppButton
                v-if="roomy"
                icon="lucide:sparkles"
                label="Suggest a dinner"
                :disabled="suggestOff"
                :aria-describedby="suggestDescribedBy"
                data-plan-suggest
                @click="openSuggest"
              />
              <AppIconButton
                v-else
                full
                variant="primary"
                icon="lucide:sparkles"
                label="Suggest a dinner"
                :disabled="suggestOff"
                :aria-describedby="suggestDescribedBy"
                data-plan-suggest
                @click="openSuggest"
              />
              <AppButton
                v-if="roomy && !wide"
                variant="secondary"
                label="Add to shopping"
                :disabled="offline || shopWhy !== null"
                :aria-describedby="shopDescribedBy"
                data-plan-shop
                data-plan-shop-from="header"
                @click="openShop('header')"
              />
            </template>
            <AppMenu label="More for the plan" :items="menuItems" />
          </div>
        </div>

        <p v-if="status === 'loading'" class="text-ink-muted">Loading the plan…</p>
        <template v-else-if="status === 'failed'">
          <p v-if="problem === planning.needsConnection" :id="offlineNoteId" class="text-ink-muted" data-plan-offline>{{ problem }}</p>
          <div v-else class="max-w-xl space-y-3">
            <AppAlert title="Could not load the plan" data-plan-problem>{{ problem }}</AppAlert>
            <AppButton variant="secondary" label="Try again" @click="load" />
          </div>
        </template>

        <template v-else-if="week">
          <button
            v-if="!wide && putOnWords && !offline"
            type="button"
            class="flex min-h-(--kf-control) w-full items-center gap-3 rounded-lg bg-tint px-3 py-2 text-left font-semibold dark:border dark:border-line"
            data-plan-shop
            data-plan-shop-from="row"
            data-plan-put-on
            @click="openShop('row')"
          >
            <AppIcon name="lucide:shopping-cart" class="size-5 shrink-0" aria-hidden="true" />
            <span class="min-w-0 flex-1">{{ putOnWords }}</span>
            <AppIcon name="lucide:chevron-right" class="size-5 shrink-0" aria-hidden="true" />
          </button>
          <p v-if="offline" :id="offlineNoteId" class="text-sm text-ink-muted" data-plan-offline>Offline: the plan as last read on this device.</p>
          <PlanHeld v-if="placing.held && roomy" :recipe="placing.held" :conflicts="heldConflicts" :choose-tone="chooseTone" :adds="columnShown ? null : addsWords" @put-back="placing.letGo()" />
          <p v-else-if="shelfShown && recipes.length > 0" class="text-ink-muted" data-plan-hint>
            {{ coarse ? 'Tap a recipe below, then tap its day.' : 'Drag a recipe onto a day, or click it and then click a day.' }}
          </p>
          <div v-if="suggestWhy || shopWhy" class="space-y-0.5 text-sm text-ink-muted">
            <p v-if="suggestWhy" :id="suggestNoteId" data-plan-suggest-reason>{{ suggestWhy }}</p>
            <p v-if="shopWhy" :id="shopNoteId" data-plan-shop-reason>{{ shopWhy }}</p>
          </div>
          <p v-if="waiting > 0" class="rounded-md bg-sunken px-3 py-2 text-sm" data-plan-waiting :data-count="waiting">
            {{ formatWaitingWords(waiting) }}
            <RouterLink :to="{ name: 'plan', params: { week: previousMonday } }" class="inline-flex min-h-(--kf-target) items-center underline" data-plan-waiting-last-week
              >Go to last week</RouterLink
            >
          </p>

          <div class="@container">
            <ol class="max-lg:divide-y max-lg:divide-line lg:grid lg:grid-cols-7 lg:items-stretch lg:gap-2.5 lg:@min-[52rem]:gap-3.5" data-plan-days>
              <PlanDay
                v-for="day in days"
                :key="day"
                :day="day"
                :meals="listMealsOn(day)"
                :eaters="week.eaters"
                :today="today"
                :online="!offline"
                :open-meal-id="openMeal?.id ?? null"
                :draggable="mouse && !offline"
                :placing="placing"
                :choose-tone="chooseTone"
                @add="openAdd(day)"
                @open="openDinner"
                @record="recordMeal"
              />
            </ol>
          </div>
        </template>
      </div>

      <p class="sr-only" role="status" aria-live="polite" data-plan-announcement>{{ announcement }}</p>

      <div
        v-if="week && status === 'ready' && (shelfShown || (placing.held && !roomy))"
        class="z-10 mt-auto bg-tint max-lg:[@media(min-height:37.5rem)]:sticky max-lg:bottom-(--kf-tabs-height,calc(5rem+env(safe-area-inset-bottom))) lg:bottom-0 lg:[@media(min-height:50rem)]:sticky"
      >
        <PlanHeld v-if="placing.held && !roomy" bar :recipe="placing.held" :conflicts="heldConflicts" :choose-tone="chooseTone" :adds="addsWords" @put-back="placing.letGo()" />
        <PlanShelf
          v-if="shelfShown"
          v-model:chip="chip"
          :recipes="shelf"
          :none="recipes.length === 0"
          :fits="fits"
          :held-id="placing.held?.id ?? null"
          :draggable="mouse"
          :chips-replaced="!!placing.held && !roomy"
          data-plan-shelf
          @press="pressCard"
          @drag-start="placing.startCardDrag"
          @drag-end="placing.endDrag()"
        />
      </div>

      <PlanDinnerPanel
        v-if="week && shownMeal && draft.values.value"
        v-model:open="dinnerOpen"
        :meal="shownMeal"
        :week="week"
        :today="today"
        :online="!offline"
        :values="draft.values.value"
        :listed="recipes.find((recipe) => recipe.id === shownMeal?.recipeId)"
        :choose-tone="chooseTone"
        :focus-after-close="focusAfterDinner"
        :shopping="strip"
        @change="draft.change"
        @record="recordMeal(shownMeal!)"
        @unskip="plan.skip(shownMeal!.id, false, today)"
        @cook="draft.flush()"
        @leftovers="startLeftovers(shownMeal!)"
        @move="startMove(shownMeal!)"
        @remove="askToRemove(shownMeal!)"
      />
      <PlanSuggestPanel
        v-if="week && suggestShown"
        :key="monday"
        v-model:open="suggestOpen"
        :week="week"
        :today="today"
        :online="!offline"
        :recipes="recipes"
        :fits="fits"
        :propose="(forDays, without, nights, leftoversNights, preferences, pantryFirst) => plan.propose(forDays, today, without, nights, [], leftoversNights, preferences, pantryFirst)"
        :read-wishes="plan.readWishes"
        :add="addPicks"
        :focus-after-close="focusAfterSuggest"
        :choose-tone="chooseTone"
        :shopping="strip"
        @update:open="(now) => !now && (suggestShown = false)"
      />

      <PlanShoppingPanel
        v-if="week && shopOpenings > 0"
        :key="shopOpenings"
        v-model:open="shopOpen"
        :week="week"
        :today="today"
        :online="!offline"
        :fits="fits"
        :list="shopping.list.value"
        :add="shopWeek"
        :focus-after-close="focusAfterShop"
      />

      <CookLogDialog
        v-if="recording?.recipeId && week"
        :open="true"
        :recipe-id="recording.recipeId"
        :recipe-title="getMealName(recording)"
        :scale="formatScaleText(recording.scale)"
        :cooked-on="recording.day"
        :eater-ids="recording.eaterIds"
        :planned-meal="{ week: week.week, mealId: recording.id }"
        :skip="skipRecorded"
        :focus-after-close="focusAfterDinner"
        @update:open="(now: boolean) => !now && (recording = null)"
        @saved="refresh"
      />
      <PlanMoveDialog
        v-if="moving && week"
        :open="true"
        :meal="moving"
        :monday="week.week"
        :meals="week.meals"
        :place="async (day, position) => !!(await plan.place(moving!.id, day, position))"
        @update:open="(now) => !now && (moving = null)"
      />
      <LeftoversGoDialog
        v-if="removing"
        :title="`Remove ${getMealName(removing)}?`"
        :days="listLeftoverDays(removing)"
        :confirm-label="removing.leftoverIds!.length === 1 ? 'Remove both' : `Remove all ${removing.leftoverIds!.length + 1}`"
        confirm-hook="data-plan-remove-confirm-yes"
        @keep="removing = null"
        @confirm="removeMeal(removing!)"
      />
      <LeftoversGoDialog
        v-if="swapAsked"
        :title="`Swap ${getMealName(swapAsked.old)}?`"
        :days="listLeftoverDays(swapAsked.old)"
        confirm-label="Swap"
        confirm-hook="data-swap-confirm-yes"
        @keep="swapAsked = null"
        @confirm="swapMeal(swapAsked!.recipe, swapAsked!.old)"
      />

      <CalendarFeedDialog v-if="feedOpen" v-model:open="feedOpen" />
      <PlanAddPanel
        v-if="adding"
        :open="true"
        beside
        :day="adding"
        :meals="week?.meals ?? []"
        :fits="fits"
        :online="!offline"
        :add="addChosen"
        :focus-after-close="focusAfterAdd"
        @update:open="(now) => !now && (adding = null)"
      />
      <PlanLeftoversDialog
        v-if="leftoversSource && week"
        :open="true"
        :week="week"
        :source="leftoversSource"
        :add="addMeal"
        @update:open="(now) => !now && (leftoversSource = null)"
      />
    </div>

    <PlanShoppingColumn
      v-if="columnShown && week"
      :list="shownList"
      :count="toBuyCount"
      :adds="addsWords"
      :put-on="putOnWords"
      :marked="marked"
      :choose-off="offline || shopWhy !== null"
      :choose-described-by="shopDescribedBy"
      @choose="openShop('column')"
    />
  </div>
</template>
