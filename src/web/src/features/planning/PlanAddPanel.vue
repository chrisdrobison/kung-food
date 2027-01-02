<script setup lang="ts">
import { computed, nextTick, ref, useTemplateRef, watch } from 'vue'
import type { NewPlannedMeal, PlannedMealDetail, RecipeListItem } from '@/api'
import type { FitFacts } from '@/features/pantry/pantryFit'
import { formatRecipeLine } from '@/features/recipe/list/recipeLine'
import { pickerSearchMaxLength, useRecipePicker } from '@/features/recipe/list/useRecipePicker'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppLongRows from '@/ui/AppLongRows.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import MealPicture from './MealPicture.vue'
import PlanCustomDialog from './PlanCustomDialog.vue'
import { compareByPlace } from './plannedMeals'
import { describeShelfFit, filterByChip, listShelfChips, sortForDinner, type ShelfChip } from './planShelf'
import { needsConnection } from './planningSource'
import { formatDayInWords, formatShortDay, getTodayDate } from '@/shared/weekDates'

const props = defineProps<{
  day: string
  /** Every meal of the week, for the days a recipe is already on. */
  meals: PlannedMealDetail[]
  fits: ReadonlyMap<string, FitFacts> | null
  online: boolean
  /** Instead of "Add a meal". */
  title?: string
  /** Stands beside the page on a wide screen, so another day can be chosen while it is open. */
  beside?: boolean
  /** Whether the meal was kept. */
  add: (meal: NewPlannedMeal) => Promise<boolean>
  focusAfterClose?: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const today = getTodayDate()
const mouse = useMediaQuery('(hover: hover) and (pointer: fine)')

const { draft, text, rows, loading, loadFailure, settled } = useRecipePicker(open)
const chosenChip = ref<ShelfChip>('all')
const chips = computed(() => listShelfChips(props.fits))
/** The chosen chip while it is offered, else All. */
const chip = computed(() => (chips.value.some((each) => each.value === chosenChip.value) ? chosenChip.value : 'all'))
const shown = computed(() => filterByChip(text.value ? rows.value : sortForDinner(rows.value, props.fits), chip.value, props.fits))
const none = computed(() => !text.value && rows.value.length === 0)

const plannedDays = computed(() => {
  const days = new Map<string, string[]>()
  for (const meal of [...props.meals].sort(compareByPlace)) {
    if (meal.kind === 'Recipe' && meal.recipeId) days.set(meal.recipeId, [...(days.get(meal.recipeId) ?? []), formatShortDay(meal.day)])
  }
  return days
})

const describeRecipe = (recipe: RecipeListItem) =>
  formatRecipeLine(recipe.totalMinutes == null ? undefined : Number(recipe.totalMinutes), recipe.lastCookedOn ?? undefined, today, true)
const describeFit = (recipe: RecipeListItem) => describeShelfFit(props.fits?.get(recipe.id))

const top = useTemplateRef<HTMLElement>('top')
/** Finds the search field, except on a touch screen, where focus would raise the keyboard over the recipes. */
const findFirstFocus = () => (mouse.value ? top.value?.querySelector<HTMLElement>('input') : null)

const working = ref(false)

const announcement = ref('')
watch(
  () => props.day,
  (day) => (announcement.value = `Adding to ${formatDayInWords(day)}`),
)

const customOpen = ref(false)
const customInitial = ref('')

/** The day whose own meal was kept while the dialog that asked for it was open, for the panel to close after it. */
let keptDay: string | null = null

/** Asks what the meal is, starting with the searched words unless a recipe matches them. */
function askWhatItIs() {
  const matched = settled.value && shown.value.length > 0
  customInitial.value = matched ? '' : draft.value.trim()
  keptDay = null
  customOpen.value = true
}

/** Adds `meal` and answers whether it was kept. */
async function addOnce(meal: NewPlannedMeal) {
  if (working.value) return false
  working.value = true
  try {
    return await props.add(meal)
  } finally {
    working.value = false
  }
}

const closeIfOn = (day: string) => props.day === day && (open.value = false)

async function choose(meal: NewPlannedMeal) {
  if (await addOnce(meal)) closeIfOn(meal.day)
}

async function addCustom(title: string) {
  const day = props.day
  const kept = await addOnce({ day, kind: 'Custom', title })
  if (kept && customOpen.value) keptDay = day
  else if (kept) closeIfOn(day)
  return kept
}

/** Closes the panel only once the dialog has gone, so focus is not lost with both at once. */
function closeAfterCustom() {
  const day = keptDay
  if (day) void nextTick(() => closeIfOn(day))
  return null
}
</script>

<template>
  <AppSidePanel
    v-model:open="open"
    :title="title ?? 'Add a meal'"
    :description="formatDayInWords(day)"
    :beside="beside"
    tall
    :content-key="`${chip} ${text}`"
    :focus-on-open="findFirstFocus"
    :focus-after-close="focusAfterClose"
  >
    <template #bar>
      <div ref="top" class="space-y-2.5">
        <AppSearchField v-model="draft" label="Search recipes" placeholder="Search recipes" hide-label :maxlength="pickerSearchMaxLength" data-plan-add-search @clear="draft = ''" />
        <div class="flex flex-wrap gap-1.5" role="group" aria-label="Narrow the recipes">
          <AppToggleChip v-for="each in chips" :key="each.value" :label="each.label" :pressed="chip === each.value" :data-plan-add-chip="each.value" @toggle="chosenChip = each.value" />
        </div>
        <p v-if="!online" class="text-sm text-ink-muted" data-plan-add-offline>{{ needsConnection }}</p>
      </div>
    </template>
    <div :aria-busy="working" data-plan-add-panel>
      <p class="sr-only" role="status" aria-live="polite">{{ announcement }}</p>
      <AppAlert v-if="loadFailure" class="mt-3">{{ loadFailure.message }}</AppAlert>
      <p v-else-if="loading" class="pt-3 text-ink-muted">Loading recipes…</p>
      <div v-else-if="none" class="space-y-3 pt-3">
        <p>There are no recipes to plan yet.</p>
        <AppButton variant="secondary" small label="Go to recipes" to="/recipes" />
      </div>
      <p v-else-if="shown.length === 0" class="pt-3 text-ink-muted" data-plan-add-empty>{{ rows.length === 0 ? 'No recipes match that search.' : 'No recipe fits.' }}</p>
      <ul v-else class="-mx-2 pt-1.5">
        <AppLongRows v-slot="{ item: recipe }" :items="shown" :label="(recipe) => recipe.title">
          <li>
            <button
              type="button"
              class="flex w-full min-w-0 cursor-pointer items-center gap-3 rounded-lg p-2 text-left hover:bg-tint disabled:cursor-default disabled:opacity-60"
              :disabled="!online"
              :data-recipe-id="recipe.id"
              data-plan-add-result
              @click="choose({ day, kind: 'Recipe', recipeId: recipe.id })"
            >
              <span class="block h-14 w-18 shrink-0 overflow-hidden rounded-lg">
                <MealPicture :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" />
              </span>
              <span class="min-w-0 flex-1">
                <span class="line-clamp-2 leading-snug font-semibold [overflow-wrap:anywhere]">{{ recipe.title }}</span>
                <span class="block text-sm text-ink-muted">{{ describeRecipe(recipe) }}</span>
                <span v-if="plannedDays.has(recipe.id)" class="block text-sm text-ink-muted" data-plan-add-planned>Planned for {{ plannedDays.get(recipe.id)!.join(', ') }}</span>
                <span v-if="describeFit(recipe)" class="block text-sm" :class="describeFit(recipe)!.haveAll ? 'font-semibold text-primary' : 'text-ink-muted'">
                  <span v-if="describeFit(recipe)!.haveAll" aria-hidden="true">✓ </span>{{ describeFit(recipe)!.words }}
                </span>
              </span>
              <AppIcon name="lucide:plus" class="size-5 shrink-0 text-ink-muted" aria-hidden="true" />
            </button>
          </li>
        </AppLongRows>
      </ul>
    </div>
    <template #foot>
      <AppInfo label="About these">
        <p>These add nothing to the shopping list and have no allergy warnings.</p>
        <p>For leftovers of a planned recipe, open that meal and choose Plan leftovers.</p>
      </AppInfo>
      <AppButton variant="secondary" label="Leftovers" :disabled="!online || working" data-plan-add-leftovers @click="choose({ day, kind: 'Leftovers' })" />
      <AppButton variant="secondary" label="Eating out" :disabled="!online || working" data-plan-add-eating-out @click="choose({ day, kind: 'EatingOut' })" />
      <AppButton variant="secondary" label="Something else" :disabled="!online || working" data-plan-add-custom @click="askWhatItIs" />
    </template>
  </AppSidePanel>
  <PlanCustomDialog
    v-model:open="customOpen"
    :day="day"
    :initial="customInitial"
    :add="addCustom"
    :focus-after-close="closeAfterCustom"
  />
</template>
