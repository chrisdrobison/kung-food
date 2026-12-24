import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import type { WeekPlanDetail } from '@/api'
import { useLiveStore } from '@/features/live/useLiveStore'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import { previewShopping, type ShoppingPreview } from './planningSource'
import { addDays } from './weekDates'
import { listMealsToPutOn } from './weekShopping'

interface PageState {
  week: () => WeekPlanDetail | null
  today: () => string
  offline: () => boolean
  /** A change of the plan is on its way, so the week shown may be stale. */
  changing: () => boolean
  heldId: () => string | null
}

/** The shopping list with the week and a held recipe on it, as the plan shows it; the list as it is until that is read, or when it cannot be. */
export function useWeekShopping(page: PageState) {
  const shopping = useShoppingList()
  const live = useLiveStore()
  const preview = shallowRef<{ monday: string; heldId: string | null; answer: ShoppingPreview } | null>(null)
  const pantryVersion = ref(0)
  let latest = 0

  const ask = computed(() => {
    const week = page.week()
    if (!week || page.offline() || addDays(week.week, 6) < page.today()) return null
    const meals = listMealsToPutOn(week, page.today())
    const heldId = page.heldId()
    if (meals.length === 0 && !heldId) return null
    return { monday: week.week, heldId, mealIds: meals.map((meal) => meal.id), scales: meals.map((meal) => `${meal.scale.numerator}/${meal.scale.denominator}`) }
  })
  const askKey = computed(() => (ask.value ? JSON.stringify([ask.value, shopping.list.value?.version, pantryVersion.value]) : null))

  watch(
    [askKey, () => page.changing()],
    async ([key, changing]) => {
      const mine = ++latest
      const asked = ask.value
      if (key === null || !asked) {
        preview.value = null
        return
      }
      if (changing) return
      try {
        const answer = await previewShopping(asked.monday, asked.mealIds, true, asked.heldId)
        if (mine === latest) preview.value = { monday: asked.monday, heldId: asked.heldId, answer }
      } catch {
        if (mine === latest) preview.value = null
      }
    },
    { immediate: true },
  )

  const current = computed(() => (preview.value && preview.value.monday === page.week()?.week ? preview.value : null))
  const list = computed(() => current.value?.answer.list ?? shopping.list.value)
  const count = computed(() => (list.value?.aisles ?? []).flatMap((aisle) => aisle.items).filter((item) => !item.checked).length)
  const toPutOn = computed(() => current.value?.answer.changed.length ?? 0)
  const adds = computed(() => {
    const heldId = page.heldId()
    return heldId && current.value?.heldId === heldId ? current.value.answer.changedByRecipe.length : null
  })
  const marked = computed(() => new Set(adds.value === null ? current.value?.answer.changed : current.value?.answer.changedByRecipe))

  let stops: Array<() => void> = []
  onMounted(() => {
    stops = [shopping.follow(), live.onNotice('pantry', () => (pantryVersion.value += 1))]
    void shopping.catchUpQuietly()
  })
  onBeforeUnmount(() => stops.forEach((stop) => stop()))

  return { list, count, toPutOn, adds, marked }
}
