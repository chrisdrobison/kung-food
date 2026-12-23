<script setup lang="ts">
import { computed, ref, toRef } from 'vue'
import { RouterLink } from 'vue-router'
import type { RecipePantryFitDetail } from '@/api'
import { getTodayDate } from '@/features/planning/weekDates'
import { formatFitWords, formatSimilarFoods, formatSuggestion, formatUseSoonWords } from '@/features/pantry/pantryFit'
import { useSubstituteSuggestions } from '@/features/pantry/useSubstituteSuggestions'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppPanels from '@/ui/AppPanels.vue'
import CorrectWeightDialog from './CorrectWeightDialog.vue'
import IngredientAmount from './IngredientAmount.vue'
import RecipeNutrition from './RecipeNutrition.vue'
import RecipeToolbar from './RecipeToolbar.vue'
import { formatFactor } from './servings'
import { multiply, ratioToString } from '@/kitchen'
import { formatFoodNote, formatIngredientLabel, describeShownIngredient, isScale, parseScale, splitStepIntoPieces, weightNote, type Ingredient, type Recipe, type UnitView, type WeightUnit } from './recipeModel'

const props = withDefaults(defineProps<{ recipe: Recipe; fit?: RecipePantryFitDetail | null; linkRecipes?: boolean; correctWeights?: boolean; nutrition?: boolean }>(), { linkRecipes: true, correctWeights: false, nutrition: true })
const emit = defineEmits<{ corrected: [] }>()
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

const stepGroups = computed(() => {
  let before = 0
  return props.recipe.stepGroups.map((group) => {
    const start = before + 1
    before += group.steps.length
    return { ...group, start }
  })
})

const ingredients = computed(() => new Map(props.recipe.groups.flatMap((group) => group.ingredients).map((ingredient): [string, Ingredient] => [ingredient.id, ingredient])))

const hasEstimate = computed(
  () => units.value === 'weight' && props.recipe.groups.some((group) => group.ingredients.some((ingredient) => describeShownIngredient(ingredient, factor.value, units.value, weightUnit.value).estimate)),
)

const panels = computed(() => [
  { value: 'ingredients', label: 'Ingredients', sticky: true },
  { value: 'method', label: 'Instructions' },
  ...(props.recipe.notes.length > 0 ? [{ value: 'notes', label: 'Notes', under: 'method' }] : []),
  ...(props.nutrition && props.recipe.nutrition ? [{ value: 'nutrition', label: 'Nutrition', tab: 'method' }] : []),
])

const notCountedTexts = computed(() => (props.recipe.nutrition?.notCounted ?? []).flatMap((id) => ingredients.value.get(id)?.text ?? []))

const useSoon = computed(() => (props.fit ? formatUseSoonWords(props.fit, getTodayDate()) : ''))
const fitOfLine = computed(() => new Map(props.fit?.lines.map((line) => [line.lineId, line])))
const { offered: canSuggest, asking, ask, suggestions, none: noSuggestion, refusal } = useSubstituteSuggestions(props.recipe.id, toRef(props, 'fit'))
const findSuggestion = (lineId: string) => (fitOfLine.value.get(lineId)?.fit === 'ToBuy' ? suggestions.value.get(lineId) : undefined)
const buildLineMark = (lineId: string) => {
  if (findSuggestion(lineId)) return 'Suggestion'
  const mark = fitOfLine.value.get(lineId)?.fit
  return mark === 'Staple' ? undefined : mark
}
const markLabels: Record<string, string> = { ToBuy: 'To buy', Substitute: 'Substitute', Unrecognised: 'Check', Suggestion: 'Suggestion' }
const getSuggestionText = (lineId: string) => {
  const suggestion = findSuggestion(lineId)
  return suggestion ? formatSuggestion(suggestion.foods, suggestion.sentence) : ''
}
const getSubstitute = (lineId: string) => fitOfLine.value.get(lineId)?.substitute ?? undefined
const formatSimilarWords = (lineId: string) => formatSimilarFoods(fitOfLine.value.get(lineId)?.similar ?? [])
</script>

<template>
  <AppPanels :panels="panels" columns="minmax(20rem, 2fr) minmax(0, 3fr)">
    <template #ingredients>
      <RecipeToolbar v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" class="mb-3" :recipe-yield="recipe.yield" :groups="recipe.groups" :step-groups="recipe.stepGroups" />
      <div v-if="fit" class="mb-3">
        <div class="flex items-center gap-1">
          <p class="min-w-0 font-medium" data-fit-words>{{ formatFitWords(fit) }}</p>
          <AppInfo label="About the pantry marks"
            ><p>The marks compare this recipe with your pantry, so you know what to buy. Amounts are not compared.</p>
            <ul class="list-disc space-y-1 pl-5">
              <li>Tick: it is in your pantry.</li>
              <li>To buy: it is not in your pantry.</li>
              <li>Substitute: something in your pantry can be used instead. It is never a food someone here does not eat, but check that it is not made from one.</li>
              <li>Suggestion: an AI model’s idea for something to use instead, so judge it yourself.</li>
              <li>Check: Kung Food does not know this food, so look for it yourself.</li>
              <li>No mark: a spice, oil or baking staple your pantry does not list. Kung Food assumes you have it.</li>
            </ul></AppInfo
          >
        </div>
        <p v-if="useSoon" class="text-sm text-ink-muted" data-use-soon>{{ useSoon }}</p>
        <AppButton v-if="canSuggest" class="mt-2" variant="secondary" small label="Suggest substitutes" :loading="asking" :disabled="asking" data-suggest-substitutes @click="ask" />
        <p v-if="noSuggestion" class="mt-2 text-sm text-ink-muted" role="status" data-suggest-none>No suggestion for these foods.</p>
        <p v-if="refusal" class="mt-2 text-sm text-error" role="alert" data-suggest-refusal>{{ refusal }}</p>
      </div>
      <section v-for="group in recipe.groups" :key="group.id" :role="group.title ? 'group' : undefined" :aria-label="group.title || undefined" class="mb-8">
        <h3 v-if="group.title" class="mb-1 rounded-md bg-sunken px-3 py-1.5 font-semibold">{{ group.title }}</h3>
        <ul class="divide-y divide-line">
          <li
            v-for="ingredient in group.ingredients"
            :key="ingredient.id"
            data-ingredient
            :data-food-id="ingredient.knownFood?.id"
            :title="ingredient.knownFood ? formatFoodNote(ingredient.knownFood) : undefined"
            :aria-describedby="ingredient.knownFood ? `food-${ingredient.id}` : undefined"
            class="flex flex-wrap gap-x-3 py-2"
          >
            <IngredientAmount data-amount class="w-28 shrink-0 font-medium tabular-nums" :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" :correcting="correctWeights" @correct="startWeightCorrection(ingredient)" />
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
            <span v-if="buildLineMark(ingredient.id)" data-fit-mark :data-fit="buildLineMark(ingredient.id)" class="inline-flex h-6 shrink-0 items-center text-sm text-ink-muted">
              <template v-if="buildLineMark(ingredient.id) === 'OnHand'"
                ><AppIcon name="lucide:check" class="size-4" aria-hidden="true" /><span class="sr-only">In the pantry</span></template
              >
              <template v-else>{{ markLabels[buildLineMark(ingredient.id)!] }}</template>
            </span>
            <span v-if="getSubstitute(ingredient.id)" data-fit-substitute class="basis-full pl-31 text-sm text-ink-muted">{{ getSubstitute(ingredient.id) }}</span>
            <span v-if="getSuggestionText(ingredient.id)" data-fit-suggestion class="basis-full pl-31 text-sm text-ink-muted">{{ getSuggestionText(ingredient.id) }}</span>
            <span v-else-if="formatSimilarWords(ingredient.id)" data-fit-similar class="basis-full pl-31 text-sm text-ink-muted">{{ formatSimilarWords(ingredient.id) }}</span>
            <span v-if="ingredient.knownFood" :id="`food-${ingredient.id}`" class="sr-only">{{ formatFoodNote(ingredient.knownFood) }}</span>
          </li>
        </ul>
      </section>
      <p v-if="hasEstimate" class="text-sm text-ink-muted" data-weight-note>{{ weightNote }}</p>
      <CorrectWeightDialog v-if="correctWeights" v-model:open="correctOpen" :ingredient="correcting" @changed="emit('corrected')" />
    </template>
    <template #method>
      <section v-for="group in stepGroups" :key="group.id" class="mb-8">
        <h3 v-if="group.title" class="mb-2 rounded-md bg-sunken px-3 py-1.5 font-semibold">{{ group.title }}</h3>
        <ol :start="group.start" class="list-decimal space-y-3 pl-5">
          <li v-for="step in group.steps" :key="step.id">
            <template v-for="(piece, at) in splitStepIntoPieces(step)" :key="at">
              <span v-if="piece.lineId && ingredients.has(piece.lineId)" data-step-link class="rounded-sm bg-sunken px-1 font-medium ring-1 ring-line" :aria-describedby="`${step.id}-link-${at}`">{{
                piece.text
              }}</span>
              <template v-else>{{ piece.text }}</template>
            </template>
          </li>
        </ol>
        <div hidden>
          <template v-for="step in group.steps" :key="step.id">
            <template v-for="(piece, at) in splitStepIntoPieces(step)" :key="at">
              <span v-if="piece.lineId && ingredients.has(piece.lineId)" :id="`${step.id}-link-${at}`">Ingredient: {{ ingredients.get(piece.lineId)!.text }}</span>
            </template>
          </template>
        </div>
      </section>
    </template>
    <template #notes>
      <ol class="list-decimal space-y-3 pl-5" data-notes>
        <li v-for="(note, at) in recipe.notes" :key="at" class="whitespace-pre-line">{{ note }}</li>
      </ol>
    </template>
    <template v-if="nutrition && recipe.nutrition" #nutrition>
      <RecipeNutrition :nutrition="recipe.nutrition" :not-counted="notCountedTexts" />
    </template>
  </AppPanels>
</template>
