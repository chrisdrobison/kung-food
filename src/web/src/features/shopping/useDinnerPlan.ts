import { onBeforeUnmount, shallowRef, watch, type Ref } from 'vue'
import type { PlannedMealDetail, RecipePhotoDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { readWeek } from '@/features/planning/planningSource'
import { addDays, getMonday } from '@/features/planning/weekDates'
import { loadRecipeList } from '@/features/recipe/recipeSource'
import { useToday } from '@/features/tonight/useToday'

/** This week's and next week's meals and the recipes' photos, read while they are needed. */
export function useDinnerPlan(needed: Ref<boolean>) {
  const online = useOnline()
  const today = useToday(() => void read())
  /** Null until a plan is read, and when none can be. */
  const meals = shallowRef<PlannedMealDetail[] | null>(null)
  const photos = shallowRef<ReadonlyMap<string, RecipePhotoDetail>>(new Map())
  let latest = 0

  async function read() {
    if (!needed.value) return
    const mine = ++latest
    const monday = getMonday(today.value)
    const [weeks, listed] = await Promise.all([
      Promise.allSettled([monday, addDays(monday, 7)].map(readWeek)),
      loadRecipeList().then(
        (loaded) => loaded.data,
        () => [],
      ),
    ])
    if (mine !== latest) return
    const answered = weeks.flatMap((week) => (week.status === 'fulfilled' ? [week.value.data] : []))
    meals.value = answered.length > 0 ? answered.flatMap((week) => week.meals) : null
    photos.value = new Map(listed.flatMap((recipe) => (recipe.photo ? [[recipe.id, recipe.photo] as const] : [])))
  }

  watch([needed, today, online], () => void read(), { immediate: true })
  const stop = onHouseholdChanged(() => {
    latest += 1
    meals.value = null
    photos.value = new Map()
    void read()
  })
  onBeforeUnmount(stop)

  return { today, meals, photos }
}
