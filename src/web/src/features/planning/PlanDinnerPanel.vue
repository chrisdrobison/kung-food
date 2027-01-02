<script setup lang="ts">
import { computed, ref, shallowRef, watch } from 'vue'
import type { PlannedMealDetail, RecipeListItem, RecipePantryFitDetail, WeekPlanDetail } from '@/api'
import { describeMadeAmount } from '@/features/cookLog/cookLog'
import { loadRecipeFit } from '@/features/pantry/pantrySource'
import type { Recipe } from '@/features/recipe/recipeModel'
import { recipeFromApi } from '@/features/recipe/recipeFromApi'
import { loadRecipe } from '@/features/recipe/recipeSource'
import { formatMinutes } from '@/shared/formatMinutes'
import VerdictMark from '@/features/recipe/verdicts/VerdictMark.vue'
import { verdictMarks } from '@/features/recipe/verdicts/verdictMarks'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'
import { buildCookAddress } from './cookAddress'
import MealPicture from './MealPicture.vue'
import PlannedMealConflicts from './PlannedMealConflicts.vue'
import PlanShoppingStrip from './PlanShoppingStrip.vue'
import { getMealName, isAwaitingOutcome } from './plannedMeals'
import ScaleStepper from './ScaleStepper.vue'
import { stepScale } from './scaleSteps'
import { describeToBuy } from './toBuy'
import type { MealEdit, MealValues } from './useMealDraft'
import { formatDayInWords, formatWeekdayNumber } from '@/shared/weekDates'

const props = defineProps<{
  meal: PlannedMealDetail
  week: WeekPlanDetail
  today: string
  online: boolean
  /** Who eats, how much and the note as they are on this page. */
  values: MealValues
  /** The recipe as the list has it, for its latest verdicts. */
  listed: RecipeListItem | undefined
  chooseTone: (eaterId: string) => number
  /** The shopping list in one line at the foot; null when there is no list to show. */
  shopping: { line: string | null; count: number } | null
  focusAfterClose: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{
  change: [edit: MealEdit]
  record: []
  unskip: []
  cook: []
  leftovers: []
  move: []
  remove: []
}>()

const name = computed(() => getMealName(props.meal))
const gone = computed(() => props.meal.recipeGone)
const isRecipe = computed(() => props.meal.kind === 'Recipe' && !gone.value)
const hasRecipe = computed(() => !!props.meal.recipeId && !gone.value)
const cooked = computed(() => (props.meal.outcome.kind === 'Cooked' ? props.meal.outcome : null))
const skipped = computed(() => props.meal.outcome.kind === 'Skipped')
const description = computed(() => {
  const minutes = props.meal.totalMinutes == null ? null : formatMinutes(Number(props.meal.totalMinutes))
  return [formatWeekdayNumber(props.meal.day), ...(minutes ? [minutes] : [])].join(' · ')
})
const verdicts = computed(() => (cooked.value ? (cooked.value.verdicts ?? []) : skipped.value ? [] : (props.listed?.verdicts ?? [])))

const recipe = shallowRef<Recipe | null>(null)
const fit = shallowRef<RecipePantryFitDetail | null>(null)
let latest = 0
const readId = computed(() => (isRecipe.value ? (props.meal.recipeId ?? null) : null))

/** Reads the recipe and what the pantry says of it; an answer for a meal no longer shown is dropped. */
async function readRecipe() {
  const id = readId.value
  const mine = ++latest
  recipe.value = null
  fit.value = null
  if (!id) return
  const [loaded, said] = await Promise.allSettled([loadRecipe(id), loadRecipeFit(id)])
  if (mine !== latest) return
  if (loaded.status === 'fulfilled') recipe.value = recipeFromApi(loaded.value.data)
  if (said.status === 'fulfilled') fit.value = said.value
}
// Read again each time the panel opens; while it closes, what it shows stays.
watch(
  () => (open.value ? readId.value : undefined),
  (id) => id !== undefined && void readRecipe(),
  { immediate: true },
)

const makes = computed(() => (recipe.value?.yield?.amount ? describeMadeAmount(recipe.value.yield, props.values.scale) : null))
const toBuy = computed(() => {
  if (!props.online || cooked.value || props.meal.day < props.today || !recipe.value || !fit.value) return null
  return describeToBuy(recipe.value, fit.value, props.values.scale)
})

const note = ref(props.values.note)
watch(
  () => props.values.note,
  (now) => (note.value = now),
)
watch(note, (now) => now !== props.values.note && emit('change', { note: now.slice(0, 200) }))

const stepAmount = (direction: 1 | -1) => emit('change', (values) => ({ scale: stepScale(values.scale, direction) ?? values.scale }))

function toggleEater(id: string) {
  const now = props.values.eaterIds
  if (now.includes(id) && now.length === 1) return
  const next = now.includes(id) ? now.filter((other) => other !== id) : [...now, id]
  emit('change', { eaterIds: props.week.eaters.map((eater) => eater.id).filter((each) => next.includes(each)) })
}
</script>

<template>
  <AppSidePanel v-model:open="open" :title="name" :description="description" beside :focus-after-close="focusAfterClose">
    <template v-if="hasRecipe" #picture>
      <MealPicture :recipe-id="meal.recipeId!" :title="name" :photo="meal.photo" />
    </template>

    <div class="space-y-4" data-dinner-panel>
      <p v-if="gone" class="text-ink-muted" data-planned-gone>This recipe was deleted.</p>
      <p v-if="cooked" class="font-semibold" data-planned-cooked>
        Cooked<span v-if="cooked.cookedOn && cooked.cookedOn !== meal.day" class="font-normal text-ink-muted"> on {{ formatDayInWords(cooked.cookedOn) }}</span>
      </p>
      <div v-if="skipped" class="flex items-center gap-2">
        <p class="font-semibold">Not cooked</p>
        <AppButton small variant="quiet" label="Undo" :aria-label="`Undo, ${name} was not cooked`" :disabled="!online" data-planned-unskip @click="emit('unskip')" />
      </div>
      <ul v-if="verdicts.length > 0" class="flex flex-wrap gap-x-4 gap-y-1" aria-label="Verdicts">
        <li v-for="verdict in verdicts" :key="verdict.eaterId" class="flex items-center gap-1.5 text-sm">
          <VerdictMark :name="verdict.eaterName" :verdict="verdict.verdict" :tone="chooseTone(verdict.eaterId)" />
          <span class="font-semibold" :class="verdictMarks[verdict.verdict].ink" aria-hidden="true">{{ verdict.verdict }}</span>
        </li>
      </ul>

      <section v-if="!gone && week.eaters.length > 1" class="space-y-2">
        <h3 class="text-sm font-semibold text-ink-muted">Who is eating</h3>
        <div role="group" aria-label="Who is eating" class="flex flex-wrap gap-2">
          <AppToggleChip
            v-for="eater in week.eaters"
            :key="eater.id"
            :label="eater.name"
            :pressed="values.eaterIds.includes(eater.id)"
            :disabled="!online"
            data-dinner-eater
            :data-eater-id="eater.id"
            @toggle="toggleEater(eater.id)"
          >
            <template #leading><AppAvatar small :name="eater.name" :tone="chooseTone(eater.id)" /></template>
          </AppToggleChip>
        </div>
      </section>

      <PlannedMealConflicts :name="name" :conflicts="meal.foodConflicts" />

      <section v-if="isRecipe" class="space-y-2">
        <h3 class="text-sm font-semibold text-ink-muted">How much to cook</h3>
        <div class="flex flex-wrap items-center gap-x-4 gap-y-1">
          <ScaleStepper :scale="values.scale" :disabled="!online" @step="stepAmount" />
          <p v-if="makes" class="text-sm text-ink-muted">{{ makes }}</p>
        </div>
      </section>

      <section v-if="toBuy" class="space-y-1.5" data-dinner-to-buy>
        <h3 class="text-sm font-semibold text-ink-muted">To buy</h3>
        <ul v-if="toBuy.rows.length > 0" class="divide-y divide-line">
          <li v-for="row in toBuy.rows" :key="row.id" class="flex items-baseline justify-between gap-3 py-1.5" data-to-buy-row>
            <span class="min-w-0 break-words">{{ row.name }}</span> <span class="shrink-0 text-ink-muted tabular-nums">{{ row.amount }}</span>
          </li>
        </ul>
        <p v-if="toBuy.everything">You have everything.</p>
        <p v-if="toBuy.check > 0" class="text-sm text-ink-muted">{{ toBuy.check }} to check.</p>
        <p v-if="toBuy.have && !toBuy.everything" class="text-sm break-words text-ink-muted">{{ toBuy.have }}</p>
        <p v-if="toBuy.low" class="text-sm break-words text-tone-caution-ink">{{ toBuy.low }}</p>
        <p v-for="substitute in toBuy.substitutes" :key="substitute" class="text-sm break-words text-ink-muted">{{ substitute }}</p>
      </section>

      <AppTextarea v-if="!gone" v-model="note" label="Note" :rows="2" name="meal-note" :disabled="!online" />

      <div class="flex flex-wrap gap-2">
        <AppButton v-if="isAwaitingOutcome(meal, today)" variant="secondary" label="How was it?" :disabled="!online" data-dinner-record @click="emit('record')" />
        <AppButton
          v-if="isRecipe"
          variant="secondary"
          icon="lucide:flame"
          label="Start cooking"
          :to="buildCookAddress(meal.recipeId!, values.scale, week.week, cooked ? null : meal.id)"
          data-dinner-cook
          @click="emit('cook')"
        />
        <AppButton v-if="isRecipe" variant="secondary" label="Plan leftovers" :disabled="!online" data-dinner-leftovers @click="emit('leftovers')" />
      </div>
    </div>

    <template #foot>
      <AppButton v-if="hasRecipe" class="mr-auto" label="See the recipe" :to="`/recipes/${meal.recipeId}`" data-dinner-see />
      <AppButton v-if="!gone" variant="secondary" label="Move" :disabled="!online" data-dinner-move @click="emit('move')" />
      <AppButton variant="quiet" class="text-tone-bad-ink" label="Remove" :disabled="!online" data-dinner-remove @click="emit('remove')" />
    </template>
    <template v-if="shopping" #strip>
      <PlanShoppingStrip :line="shopping.line" :count="shopping.count" />
    </template>
  </AppSidePanel>
</template>
