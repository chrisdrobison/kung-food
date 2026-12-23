import { onBeforeUnmount, onMounted, reactive, ref, shallowRef } from 'vue'
import type { PlannedMealDetail, RecipeListItem } from '@/api'
import { findAllowedPlaces } from './plannedMeals'

export interface PlacingTarget {
  day: string
  /** The meal under the pointer that the held recipe would take the place of; null for the day. */
  mealId: string | null
}

export interface PlacingPage {
  meals: () => readonly PlannedMealDetail[]
  today: () => string
  add: (recipe: RecipeListItem, day: string) => unknown
  swap: (recipe: RecipeListItem, old: PlannedMealDetail) => unknown
  move: (meal: PlannedMealDetail, day: string) => unknown
}

/** What is held, by a press or by dragging, and what putting it on a place of the week does. */
export function usePlacing(page: PlacingPage) {
  const held = shallowRef<RecipeListItem | null>(null)
  const dragged = shallowRef<PlannedMealDetail | null>(null)
  const over = ref<PlacingTarget | null>(null)
  /** True while the recipe is held only because it is being dragged. */
  let heldByDrag = false
  let starting: ReturnType<typeof setTimeout> | undefined

  function letGo() {
    clearTimeout(starting)
    heldByDrag = false
    held.value = null
    dragged.value = null
    over.value = null
  }

  /** Holds the recipe, or lets go of it when it is held. */
  function toggle(recipe: RecipeListItem) {
    const holding = held.value?.id === recipe.id
    letGo()
    if (!holding) held.value = recipe
  }

  // What is dragged is held a moment later: a page that changes during dragstart can end the drag.
  function startCardDrag(recipe: RecipeListItem) {
    clearTimeout(starting)
    starting = setTimeout(() => {
      heldByDrag = held.value?.id !== recipe.id
      held.value = recipe
    })
  }

  function startMealDrag(meal: PlannedMealDetail) {
    letGo()
    starting = setTimeout(() => (dragged.value = meal))
  }

  function endDrag() {
    clearTimeout(starting)
    if (heldByDrag) held.value = null
    heldByDrag = false
    dragged.value = null
    over.value = null
  }

  /** Whether what is held or dragged can go on the day. */
  function canTake(day: string) {
    const meal = dragged.value
    if (meal) return day !== meal.day && findAllowedPlaces(meal, [...page.meals()], day).length > 0
    return held.value !== null
  }

  /** Whether the held recipe would take the meal's place: a dinner today or later that is not cooked. */
  const isSwappable = (meal: PlannedMealDetail) => !dragged.value && held.value !== null && meal.day >= page.today() && meal.outcome.kind !== 'Cooked'

  function put(day: string, on?: PlannedMealDetail) {
    if (!canTake(day)) return
    const meal = dragged.value
    const recipe = held.value
    const old = on && isSwappable(on) ? on : null
    letGo()
    if (meal) page.move(meal, day)
    else if (old) page.swap(recipe!, old)
    else page.add(recipe!, day)
  }

  function letGoOnEscape(event: KeyboardEvent) {
    if (event.key !== 'Escape' || event.defaultPrevented) return
    if ((event.target as Element).closest?.('[role="dialog"], [role="alertdialog"], [role="menu"]')) return
    letGo()
  }
  onMounted(() => document.addEventListener('keydown', letGoOnEscape))
  onBeforeUnmount(() => {
    clearTimeout(starting)
    document.removeEventListener('keydown', letGoOnEscape)
  })

  /** Says what is under the pointer; null when it left. */
  const hover = (target: PlacingTarget | null) => (over.value = target)

  return reactive({
    held,
    dragged,
    over,
    toggle,
    letGo,
    startCardDrag,
    startMealDrag,
    endDrag,
    canTake,
    isSwappable,
    put,
    hover,
  })
}

export type Placing = ReturnType<typeof usePlacing>
