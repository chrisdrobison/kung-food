<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { PlannedMealDetail, WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import { ratio, add as sum, ONE, type Ratio } from '@/kitchen/rational'
import { factorWords } from '@/features/recipe/servings'
import { loadPantry } from '@/features/pantry/pantrySource'
import { loadShoppingList, failureMessage } from '@/features/shopping/shoppingSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { dayInWords, weekDays } from './weekDates'

const props = defineProps<{
  week: WeekPlanDetail
  today: string
  /** The answer, or null when the change was not kept. */
  add: (mealIds: string[], leaveOutPantry: boolean) => Promise<WeekAddedToShoppingListDetail | null>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const addable = (meal: PlannedMealDetail) => meal.kind === 'Recipe' && !meal.recipeGone
const days = computed(() =>
  weekDays(props.week.week)
    .map((day) => ({
      day,
      meals: props.week.meals.filter((meal) => meal.day === day && addable(meal)).sort((a, b) => Number(a.position) - Number(b.position)),
    }))
    .filter((entry) => entry.meals.length > 0),
)
const meals = computed(() => days.value.flatMap((entry) => entry.meals))

// Meals on days before today start unticked.
const ticked = ref<Record<string, boolean>>(Object.fromEntries(meals.value.map((meal) => [meal.id, meal.day >= props.today])))
const none = computed(() => !meals.value.some((meal) => ticked.value[meal.id]))

const onList = ref<Set<string> | null>(null)
const checkFailed = ref<string | null>(null)
// Whether the pantry holds a food that is not out; null until it is read. A failed read counts as none.
const pantryHasFood = ref<boolean | null>(null)
const leaveOutPantry = ref(true)
onMounted(() => {
  void readShoppingList()
  void readPantry()
})
async function readPantry() {
  try {
    const pantry = await loadPantry()
    pantryHasFood.value = pantry.locations.some((location) => location.stock.some((stock) => stock.state !== 'Out'))
  } catch {
    pantryHasFood.value = false
  }
}
async function readShoppingList() {
  try {
    const list = await loadShoppingList()
    onList.value = new Set(
      list.aisles.flatMap((aisle) => aisle.items.flatMap((item) => item.contributions.flatMap((line) => (line.recipeId ? [line.recipeId] : [])))),
    )
  } catch (error) {
    checkFailed.value = failureMessage(error)
  }
}

const scaleOf = (meal: PlannedMealDetail): Ratio => ratio(BigInt(meal.scale.numerator), BigInt(meal.scale.denominator))

// What each recipe among the ticked meals goes on at: the exact sum of its meals' scales.
const recipes = computed(() => {
  const found = new Map<string, { id: string; title: string; count: number; scale: Ratio }>()
  for (const meal of meals.value) {
    if (!ticked.value[meal.id] || !meal.recipeId) continue
    const known = found.get(meal.recipeId)
    if (known) {
      known.count += 1
      known.scale = sum(known.scale, scaleOf(meal))
    } else found.set(meal.recipeId, { id: meal.recipeId, title: meal.title ?? '', count: 1, scale: scaleOf(meal) })
  }
  return [...found.values()]
})
const replaced = computed(() => recipes.value.filter((recipe) => onList.value?.has(recipe.id)))
const repeated = computed(() => recipes.value.filter((recipe) => recipe.count > 1))

const scaleWords = (meal: PlannedMealDetail) => {
  const scale = scaleOf(meal)
  return scale.n === ONE.n && scale.d === ONE.d ? null : factorWords(scale)
}

const working = ref(false)
const done = ref<WeekAddedToShoppingListDetail | null>(null)
async function confirm() {
  if (working.value || none.value || !onList.value || pantryHasFood.value === null) return
  working.value = true
  try {
    done.value = await props.add(
      meals.value.filter((meal) => ticked.value[meal.id]).map((meal) => meal.id),
      pantryHasFood.value === true && leaveOutPantry.value,
    )
  } finally {
    working.value = false
  }
}
const added = computed(() => Number(done.value?.recipesAdded ?? 0))

const namedMost = 8
const leftOutWords = computed(() => {
  const foods = done.value?.leftOut ?? []
  if (foods.length === 0) return ''
  const named = foods.slice(0, namedMost).map((food) => `${food.name.toLowerCase()}${food.low ? ' (low)' : ''}`)
  const more = foods.length - named.length
  return more > 0 ? `Left out, in the pantry: ${named.join(', ')}, and ${more} more.` : `Left out, in the pantry: ${named.join(', ')}.`
})
</script>

<template>
  <AppDialog v-model:open="open" title="Add the week to the shopping list">
    <div v-if="done" class="space-y-3" data-plan-shop-done>
      <p>{{ added === 1 ? 'Added 1 recipe to the shopping list.' : `Added ${added} recipes to the shopping list.` }}</p>
      <p v-if="leftOutWords" data-plan-shop-left-out>{{ leftOutWords }}</p>
      <RouterLink to="/shopping" class="inline-flex min-h-(--kf-target) items-center underline" data-plan-shop-link @click="open = false"
        >Open the shopping list</RouterLink
      >
    </div>
    <form v-else id="plan-shop-form" class="space-y-3" data-plan-shop-dialog :data-pantry-read="pantryHasFood !== null" @submit.prevent="confirm">
      <section v-for="entry in days" :key="entry.day" class="space-y-1" data-plan-shop-day :data-date="entry.day">
        <h3 class="font-semibold">{{ dayInWords(entry.day) }}</h3>
        <ul class="divide-y divide-line">
          <li v-for="meal in entry.meals" :key="meal.id">
            <AppCheckbox
              v-model="ticked[meal.id]"
              :label="`${meal.title}${scaleWords(meal) ? ` (${scaleWords(meal)})` : ''}`"
              :data-meal-id="meal.id"
              data-plan-shop-meal
            />
          </li>
        </ul>
      </section>
      <div v-if="pantryHasFood" class="flex items-center gap-1" data-plan-shop-pantry>
        <AppCheckbox v-model="leaveOutPantry" label="Leave out what the pantry has" />
        <AppInfo label="About leaving out what the pantry has"
          ><p>Foods the pantry has, and staples such as salt and oil, stay off the list. Amounts are not compared.</p></AppInfo
        >
      </div>
      <p v-if="onList === null && !checkFailed" class="text-ink-muted">Checking what is on the shopping list…</p>
      <AppAlert v-if="checkFailed" title="Could not read the shopping list">{{ checkFailed }}</AppAlert>
      <ul v-if="repeated.length > 0" class="space-y-1 text-sm">
        <li v-for="recipe in repeated" :key="recipe.id" data-plan-shop-total :data-recipe-id="recipe.id">
          {{ recipe.title }} is planned {{ recipe.count }} times and goes on once, at {{ factorWords(recipe.scale) }}.
        </li>
      </ul>
      <ul v-if="replaced.length > 0" class="space-y-1 text-sm">
        <li v-for="recipe in replaced" :key="recipe.id" data-plan-shop-replaces :data-recipe-id="recipe.id">
          {{ recipe.title }} is already on the list: its share is replaced, lines you left out included.
        </li>
      </ul>
      <AppAlert v-if="problem" data-plan-problem>{{ problem }}</AppAlert>
    </form>
    <template #actions>
      <AppButton variant="secondary" :label="done ? 'Close' : 'Cancel'" @click="open = false" />
      <AppButton
        v-if="!done"
        type="submit"
        form="plan-shop-form"
        label="Add to list"
        :loading="working"
        :disabled="none || onList === null || pantryHasFood === null"
        data-plan-shop-confirm
      />
    </template>
  </AppDialog>
</template>
