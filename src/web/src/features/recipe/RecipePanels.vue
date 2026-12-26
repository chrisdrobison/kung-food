<script setup lang="ts">
import { computed, nextTick, ref, toRef } from 'vue'
import { RouterLink } from 'vue-router'
import type { CookLogSummaryDetail, RecipePantryFitDetail } from '@/api'
import { getTodayDate } from '@/features/planning/weekDates'
import { formatFitWords, formatSimilarFoods, formatSuggestion, formatUseSoonWords } from '@/features/pantry/pantryFit'
import { useSubstituteSuggestions } from '@/features/pantry/useSubstituteSuggestions'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import type { AppIconName } from '@/ui/icons'
import AppInfo from '@/ui/AppInfo.vue'
import AppPanels from '@/ui/AppPanels.vue'
import CorrectWeightDialog from './CorrectWeightDialog.vue'
import type { StepTime } from './cook/stepTimes'
import IngredientAmount from './IngredientAmount.vue'
import LastCookNote from './LastCookNote.vue'
import RecipeNutrition from './RecipeNutrition.vue'
import RecipeSteps, { type StepTimers } from './RecipeSteps.vue'
import RecipeToolbar from './RecipeToolbar.vue'
import { formatFactor } from './servings'
import { multiply, ratioToString } from '@/kitchen'
import { formatFoodNote, formatIngredientLabel, describeShownIngredient, isScale, parseScale, weightNote, type Ingredient, type Recipe, type UnitView, type WeightUnit } from './recipeModel'

const props = withDefaults(defineProps<{ recipe: Recipe; fit?: RecipePantryFitDetail | null; linkRecipes?: boolean; correctWeights?: boolean; nutrition?: boolean; cookLog?: CookLogSummaryDetail | null; timers?: StepTimers }>(), { linkRecipes: true, correctWeights: false, nutrition: true })
const emit = defineEmits<{ corrected: []; time: [step: number, time: StepTime] }>()
const scale = defineModel<string>('scale', { required: true })
const units = defineModel<UnitView>('units', { required: true })
const weightUnit = defineModel<WeightUnit>('weightUnit', { required: true })

const factor = computed(() => parseScale(scale.value))

const correcting = ref<Ingredient | null>(null)
const correctOpen = ref(false)
const startWeightCorrection = (ingredient: Ingredient) => {
  correcting.value = ingredient
  correctOpen.value = true
}

/** How much of the linked recipe the line asks for at this page's scale, or null when the line has no factor or it is not a scale the app can keep. */
const getSubRecipeTimes = (ingredient: Ingredient) => {
  const scaled = ingredient.subRecipe?.scale
  const times = scaled ? multiply(scaled, factor.value) : null
  return times && isScale(ratioToString(times)) ? times : null
}
const buildSubRecipeLink = (ingredient: Ingredient) => {
  const times = getSubRecipeTimes(ingredient)
  return { name: 'recipe', params: { recipeId: ingredient.subRecipe!.id }, ...(times ? { query: { scale: ratioToString(times) } } : {}) }
}

const ingredients = computed(() => new Map(props.recipe.groups.flatMap((group) => group.ingredients).map((ingredient): [string, Ingredient] => [ingredient.id, ingredient])))

const groupTitles = computed(() => new Map(props.recipe.groups.flatMap(({ title, ingredients: lines }) => (title ? lines.map((line): [string, string] => [line.id, title]) : []))))

const hasEstimate = computed(
  () => units.value === 'weight' && props.recipe.groups.some((group) => group.ingredients.some((ingredient) => describeShownIngredient(ingredient, factor.value, units.value, weightUnit.value).estimate)),
)

const panels = computed(() => [
  { value: 'ingredients', label: 'Ingredients', sticky: true },
  { value: 'method', label: 'Instructions' },
  ...(props.recipe.notes.length > 0 ? [{ value: 'notes', label: 'Notes', under: 'method' }] : []),
  ...(props.nutrition && props.recipe.nutrition ? [{ value: 'nutrition', label: 'Nutrition', under: 'method' }] : []),
])

const notCountedTexts = computed(() => (props.recipe.nutrition?.notCounted ?? []).flatMap((id) => ingredients.value.get(id)?.text ?? []))

const useSoon = computed(() => (props.fit ? formatUseSoonWords(props.fit, getTodayDate()) : ''))
const fitOfLine = computed(() => new Map(props.fit?.lines.map((line) => [line.lineId, line])))
const { offered: canSuggest, asking, ask, suggestions, none: noSuggestion, refusal } = useSubstituteSuggestions(props.recipe.id, toRef(props, 'fit'))
const findSuggestion = (lineId: string) => (fitOfLine.value.get(lineId)?.fit === 'ToBuy' ? suggestions.value.get(lineId) : undefined)
/** What a line has to do about the pantry: nothing for a food that is there, or that Kung Food assumes. */
const findLineMark = (lineId: string) => {
  if (findSuggestion(lineId)) return 'Suggestion'
  const line = fitOfLine.value.get(lineId)
  if (line?.fit === 'OnHand') return line.low ? 'Low' : undefined
  return line?.fit === 'Staple' ? undefined : line?.fit
}
const marks: Record<string, { label: string; tone: 'neutral' | 'caution' | 'bad'; icon?: AppIconName }> = {
  Low: { label: 'Low', tone: 'caution', icon: 'lucide:info' },
  ToBuy: { label: 'Buy', tone: 'bad', icon: 'lucide:triangle-alert' },
  Substitute: { label: 'Substitute', tone: 'neutral' },
  Suggestion: { label: 'Suggestion', tone: 'neutral' },
  Unrecognised: { label: 'Check', tone: 'neutral' },
}
const getSuggestionText = (lineId: string) => {
  const suggestion = findSuggestion(lineId)
  return suggestion ? formatSuggestion(suggestion.foods, suggestion.sentence) : ''
}
const getSubstitute = (lineId: string) => fitOfLine.value.get(lineId)?.substitute ?? undefined
const formatSimilarWords = (lineId: string) => formatSimilarFoods(fitOfLine.value.get(lineId)?.similar ?? [])

const root = ref<HTMLElement | null>(null)
const panelsView = ref<InstanceType<typeof AppPanels> | null>(null)
/** Shows the step and moves focus to it, or to its timer's button. */
async function showStep(step: number, onButton = false) {
  panelsView.value?.showPanel('method')
  await nextTick()
  const row = root.value?.querySelector<HTMLElement>(`[data-step="${step}"]`)
  const target = (onButton ? row?.querySelector<HTMLElement>('[data-step-timer]') : null) ?? row
  target?.focus()
  row?.scrollIntoView?.({ block: 'center' })
}
defineExpose({ showStep })
</script>

<template>
  <div ref="root">
    <AppPanels ref="panelsView" :panels="panels" columns="minmax(20rem, 26.25rem) minmax(0, 46rem)">
      <template #above><LastCookNote :cook-log="cookLog" /></template>
      <template #ingredients>
        <RecipeToolbar v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" class="mb-2 lg:mb-3" :recipe-yield="recipe.yield" :groups="recipe.groups" :step-groups="recipe.stepGroups" />
        <section v-for="group in recipe.groups" :key="group.id" :role="group.title ? 'group' : undefined" :aria-label="group.title || undefined" class="mb-5.5">
          <h3 v-if="group.title" class="mb-1 text-lg lg:mb-2">{{ group.title }}</h3>
          <ul>
            <li
              v-for="ingredient in group.ingredients"
              :key="ingredient.id"
              data-ingredient
              :data-food-id="ingredient.knownFood?.id"
              :title="ingredient.knownFood ? formatFoodNote(ingredient.knownFood) : undefined"
              :aria-describedby="ingredient.knownFood ? `food-${ingredient.id}` : undefined"
              class="flex min-h-11 flex-wrap content-center items-center gap-x-3.5 border-t border-line py-2"
            >
              <IngredientAmount data-amount class="w-19.5 shrink-0 font-bold tabular-nums" :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" :correcting="correctWeights" @correct="startWeightCorrection(ingredient)" />
              <div class="min-w-0 flex-1">
                <span data-name>{{ formatIngredientLabel(ingredient) }}</span>
                <span v-if="describeShownIngredient(ingredient, factor, units, weightUnit).tasteAdjust" data-taste-adjust class="block text-sm text-ink-muted">taste and adjust</span>
                <span v-if="describeShownIngredient(ingredient, factor, units, weightUnit).notScaled" data-not-scaled class="block text-sm text-ink-muted">not scaled</span>
              </div>
              <span v-if="ingredient.subRecipe" data-sub-recipe class="basis-full text-sm text-ink-muted">
                <RouterLink v-if="linkRecipes" :to="buildSubRecipeLink(ingredient)" class="inline-flex min-h-(--kf-hit) items-center underline">Recipe: {{ ingredient.subRecipe.title }}{{ getSubRecipeTimes(ingredient) ? `, at ${formatFactor(getSubRecipeTimes(ingredient)!)}` : '' }}</RouterLink>
                <template v-else>Recipe: {{ ingredient.subRecipe.title }}</template>
                <template v-if="linkRecipes && ingredient.quantity && !getSubRecipeTimes(ingredient)">
                  {{ ' ' }}<span class="inline-flex items-center gap-1 whitespace-nowrap">
                    <span data-not-scaled>· Not scaled</span>
                    <AppInfo label="Why not scaled"
                      ><p>Kung Food cannot match this amount to what the linked recipe makes, so choose how much to make yourself when you open it.</p>
                      <p>Or edit this line to use the same kind of measure as the amount that recipe says it makes: weight, volume or a count (2 pie crusts). Batches (1 batch) always work.</p></AppInfo
                    >
                  </span>
                </template>
              </span>
              <span v-if="findLineMark(ingredient.id)" data-fit-mark :data-fit="findLineMark(ingredient.id)" class="inline-flex shrink-0 items-center">
                <AppChip :label="marks[findLineMark(ingredient.id)!]!.label" :tone="marks[findLineMark(ingredient.id)!]!.tone" :icon="marks[findLineMark(ingredient.id)!]!.icon" />
              </span>
              <span v-if="getSubstitute(ingredient.id)" data-fit-substitute class="basis-full pl-23 text-sm text-ink-muted">{{ getSubstitute(ingredient.id) }}</span>
              <span v-if="getSuggestionText(ingredient.id)" data-fit-suggestion class="basis-full pl-23 text-sm text-ink-muted">{{ getSuggestionText(ingredient.id) }}</span>
              <span v-else-if="formatSimilarWords(ingredient.id)" data-fit-similar class="basis-full pl-23 text-sm text-ink-muted">{{ formatSimilarWords(ingredient.id) }}</span>
              <span v-if="ingredient.knownFood" :id="`food-${ingredient.id}`" class="sr-only">{{ formatFoodNote(ingredient.knownFood) }}</span>
            </li>
          </ul>
        </section>
        <div v-if="fit" class="mb-3">
          <div class="flex items-center gap-1">
            <p class="min-w-0 font-medium" data-fit-words>{{ formatFitWords(fit) }}</p>
            <AppInfo label="About the pantry marks"
              ><p>The marks compare this recipe with your pantry, so you know what to buy. Amounts are not compared.</p>
              <ul class="list-disc space-y-1 pl-5">
                <li>Buy: it is not in your pantry.</li>
                <li>Low: your pantry says you are running low on it.</li>
                <li>Substitute: something in your pantry can be used instead. It is never a food someone here does not eat, but check that it is not made from one.</li>
                <li>Suggestion: an AI model’s idea for something to use instead, so judge it yourself.</li>
                <li>Check: Kung Food does not know this food, so look for it yourself.</li>
                <li>No mark: it is in the pantry, or it is a spice, oil or baking staple Kung Food assumes you have.</li>
              </ul></AppInfo
            >
          </div>
          <p v-if="useSoon" class="text-sm text-ink-muted" data-use-soon>{{ useSoon }}</p>
          <AppButton v-if="canSuggest" class="mt-2" variant="secondary" small label="Suggest substitutes" :loading="asking" :disabled="asking" data-suggest-substitutes @click="ask" />
          <p v-if="noSuggestion" class="mt-2 text-sm text-ink-muted" role="status" data-suggest-none>No suggestion for these foods.</p>
          <p v-if="refusal" class="mt-2 text-sm text-error" role="alert" data-suggest-refusal>{{ refusal }}</p>
        </div>
        <p v-if="hasEstimate" class="text-sm text-ink-muted" data-weight-note>{{ weightNote }}</p>
        <CorrectWeightDialog v-if="correctWeights" v-model:open="correctOpen" :ingredient="correcting" @changed="emit('corrected')" />
      </template>
      <template #method="{ wide }">
        <LastCookNote v-if="wide" :cook-log="cookLog" />
        <RecipeSteps :step-groups="recipe.stepGroups" :ingredients="ingredients" :group-titles="groupTitles" :factor="factor" :units="units" :weight-unit="weightUnit" :timers="timers" @time="(step, time) => emit('time', step, time)" />
      </template>
      <template #notes>
        <p v-if="recipe.notes.length === 1" class="max-w-[34em] text-[1.0625rem] whitespace-pre-line" data-notes>{{ recipe.notes[0] }}</p>
        <ol v-else class="max-w-[34em] list-decimal space-y-3 pl-5 text-[1.0625rem]" data-notes>
          <li v-for="(note, at) in recipe.notes" :key="at" class="whitespace-pre-line">{{ note }}</li>
        </ol>
      </template>
      <template v-if="nutrition && recipe.nutrition" #nutrition>
        <RecipeNutrition :nutrition="recipe.nutrition" :not-counted="notCountedTexts" />
      </template>
    </AppPanels>
  </div>
</template>
