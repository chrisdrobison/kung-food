<script setup lang="ts">
import { computed, ref, toRef } from 'vue'
import { RouterLink } from 'vue-router'
import type { RecipePantryFitDetail } from '@/api'
import { todayLocal } from '@/features/cookLog/cookLog'
import { fitWords, similarWords, suggestionWords, useSoonWords } from '@/features/pantry/pantryFit'
import { useSubstituteSuggestions } from '@/features/pantry/useSubstituteSuggestions'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppPanels from '@/ui/AppPanels.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import CorrectWeightDialog from './CorrectWeightDialog.vue'
import IngredientAmount from './IngredientAmount.vue'
import RecipeNutrition from './RecipeNutrition.vue'
import RecipeScale from './RecipeScale.vue'
import { factorWords } from './servings'
import { multiply, ratioToString } from '@/kitchen'
import { foodNote, ingredientLabel, ingredientShown, isScale, parseScale, stepPieces, unitOptions, weightNote, weightUnitOptions, type Ingredient, type Recipe, type UnitView, type WeightUnit } from './recipeView'

const props = withDefaults(defineProps<{ recipe: Recipe; fit?: RecipePantryFitDetail | null; linkRecipes?: boolean; correctWeights?: boolean; nutrition?: boolean }>(), { linkRecipes: true, correctWeights: false, nutrition: true })
const emit = defineEmits<{ corrected: [] }>()
const scale = defineModel<string>('scale', { required: true })
const units = defineModel<UnitView>('units', { required: true })
const weightUnit = defineModel<WeightUnit>('weightUnit', { required: true })

const factor = computed(() => parseScale(scale.value))

const correcting = ref<Ingredient | null>(null)
const correctOpen = ref(false)
const correct = (ingredient: Ingredient) => {
  correcting.value = ingredient
  correctOpen.value = true
}

/** How much of the linked recipe the line asks for at this page's scale, or null when the line has no factor or it is not a scale the app can keep. */
const subRecipeTimes = (ingredient: Ingredient) => {
  const scaled = ingredient.subRecipe?.scale
  const times = scaled ? multiply(scaled, factor.value) : null
  return times && isScale(ratioToString(times)) ? times : null
}
const subRecipeTo = (ingredient: Ingredient) => {
  const times = subRecipeTimes(ingredient)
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
  () => units.value === 'weight' && props.recipe.groups.some((group) => group.ingredients.some((ingredient) => ingredientShown(ingredient, factor.value, units.value, weightUnit.value).estimate)),
)

const panels = computed(() => [
  { value: 'ingredients', label: 'Ingredients', sticky: true },
  { value: 'method', label: 'Instructions' },
  ...(props.recipe.notes.length > 0 ? [{ value: 'notes', label: 'Notes', under: 'method' }] : []),
  ...(props.nutrition && props.recipe.nutrition ? [{ value: 'nutrition', label: 'Nutrition', tab: 'method' }] : []),
])

const notCountedTexts = computed(() => (props.recipe.nutrition?.notCounted ?? []).flatMap((id) => ingredients.value.get(id)?.text ?? []))

const useSoon = computed(() => (props.fit ? useSoonWords(props.fit, todayLocal()) : ''))
const fitOfLine = computed(() => new Map(props.fit?.lines.map((line) => [line.lineId, line])))
const { offered: canSuggest, asking, ask, suggestions, none: noSuggestion, refusal } = useSubstituteSuggestions(props.recipe.id, toRef(props, 'fit'))
const suggested = (lineId: string) => (fitOfLine.value.get(lineId)?.fit === 'ToBuy' ? suggestions.value.get(lineId) : undefined)
const markOf = (lineId: string) => {
  if (suggested(lineId)) return 'Suggestion'
  const mark = fitOfLine.value.get(lineId)?.fit
  return mark === 'Staple' ? undefined : mark
}
const markLabels: Record<string, string> = { ToBuy: 'To buy', Substitute: 'Substitute', Unrecognised: 'Check', Suggestion: 'Suggestion' }
const suggestionOf = (lineId: string) => {
  const suggestion = suggested(lineId)
  return suggestion ? suggestionWords(suggestion.foods, suggestion.sentence) : ''
}
const substituteOf = (lineId: string) => fitOfLine.value.get(lineId)?.substitute ?? undefined
const similarOf = (lineId: string) => similarWords(fitOfLine.value.get(lineId)?.similar ?? [])
</script>

<template>
  <AppPanels :panels="panels" columns="minmax(20rem, 2fr) minmax(0, 3fr)">
    <template #ingredients>
      <div class="mb-5 grid max-w-md gap-3">
        <div class="flex items-center gap-1">
          <AppSegmentedControl v-model="units" class="min-w-0 flex-1" label="Units" :options="unitOptions" />
          <AppInfo v-if="hasEstimate" label="About estimated weights"
            ><p data-weight-note>{{ weightNote }}</p></AppInfo
          >
        </div>
        <AppSegmentedControl v-if="units === 'weight'" v-model="weightUnit" label="Weight in" :options="weightUnitOptions" />
        <RecipeScale v-model="scale" :recipe-yield="recipe.yield" :groups="recipe.groups" :step-groups="recipe.stepGroups" />
      </div>
      <div v-if="fit" class="mb-3">
        <div class="flex items-center gap-1">
          <p class="min-w-0 font-medium" data-fit-words>{{ fitWords(fit) }}</p>
          <AppInfo label="About the pantry marks"
            ><p>Check means the food list does not know this line. Substitute means something in your pantry can stand in. It skips the foods your eaters do not eat, but not foods made from them. Spices, oils and baking staples are marked only when your pantry says they are out. Suggestion means a model proposed it, so check it first.</p></AppInfo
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
            :title="ingredient.knownFood ? foodNote(ingredient.knownFood) : undefined"
            :aria-describedby="ingredient.knownFood ? `food-${ingredient.id}` : undefined"
            class="flex flex-wrap gap-x-3 py-2"
          >
            <IngredientAmount data-amount class="w-28 shrink-0 font-medium tabular-nums" :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" :correcting="correctWeights" @correct="correct(ingredient)" />
            <div class="min-w-0 flex-1">
              <span data-name>{{ ingredientLabel(ingredient) }}</span>
              <span v-if="ingredientShown(ingredient, factor, units, weightUnit).tasteAdjust" data-taste-adjust class="block text-sm text-ink-muted">taste and adjust</span>
              <span v-if="ingredientShown(ingredient, factor, units, weightUnit).notScaled" data-not-scaled class="block text-sm text-ink-muted">not scaled</span>
            </div>
            <span v-if="ingredient.subRecipe" data-sub-recipe class="basis-full text-sm text-ink-muted">
              <RouterLink v-if="linkRecipes" :to="subRecipeTo(ingredient)" class="inline-flex min-h-(--kf-hit) items-center underline">Recipe: {{ ingredient.subRecipe.title }}{{ subRecipeTimes(ingredient) ? `, at ${factorWords(subRecipeTimes(ingredient)!)}` : '' }}</RouterLink>
              <template v-else>Recipe: {{ ingredient.subRecipe.title }}</template>
              <template v-if="linkRecipes && ingredient.quantity && !subRecipeTimes(ingredient)">
                {{ ' ' }}<span class="inline-flex items-center gap-1 whitespace-nowrap">
                  <span data-not-scaled>· Not scaled</span>
                  <AppInfo label="Why not scaled"
                    ><p>A linked recipe scales when the line and its yield are both weights or both volumes, when the line counts batches (1 batch), or when it counts what the yield counts (2 pie crusts).</p></AppInfo
                  >
                </span>
              </template>
            </span>
            <span v-if="markOf(ingredient.id)" data-fit-mark :data-fit="markOf(ingredient.id)" class="inline-flex h-6 shrink-0 items-center text-sm text-ink-muted">
              <template v-if="markOf(ingredient.id) === 'OnHand'"
                ><AppIcon name="lucide:check" class="size-4" aria-hidden="true" /><span class="sr-only">In the pantry</span></template
              >
              <template v-else>{{ markLabels[markOf(ingredient.id)!] }}</template>
            </span>
            <span v-if="substituteOf(ingredient.id)" data-fit-substitute class="basis-full pl-31 text-sm text-ink-muted">{{ substituteOf(ingredient.id) }}</span>
            <span v-if="suggestionOf(ingredient.id)" data-fit-suggestion class="basis-full pl-31 text-sm text-ink-muted">{{ suggestionOf(ingredient.id) }}</span>
            <span v-else-if="similarOf(ingredient.id)" data-fit-similar class="basis-full pl-31 text-sm text-ink-muted">{{ similarOf(ingredient.id) }}</span>
            <span v-if="ingredient.knownFood" :id="`food-${ingredient.id}`" class="sr-only">{{ foodNote(ingredient.knownFood) }}</span>
          </li>
        </ul>
      </section>
      <CorrectWeightDialog v-if="correctWeights" v-model:open="correctOpen" :ingredient="correcting" @changed="emit('corrected')" />
    </template>
    <template #method>
      <section v-for="group in stepGroups" :key="group.id" class="mb-5">
        <h3 v-if="group.title" class="mb-2 font-semibold">{{ group.title }}</h3>
        <ol :start="group.start" class="list-decimal space-y-3 pl-5">
          <li v-for="step in group.steps" :key="step.id">
            <template v-for="(piece, at) in stepPieces(step)" :key="at">
              <span v-if="piece.lineId && ingredients.has(piece.lineId)" data-step-link class="rounded-sm bg-sunken px-1 font-medium ring-1 ring-line" :aria-describedby="`${step.id}-link-${at}`">{{
                piece.text
              }}</span>
              <template v-else>{{ piece.text }}</template>
            </template>
          </li>
        </ol>
        <div hidden>
          <template v-for="step in group.steps" :key="step.id">
            <template v-for="(piece, at) in stepPieces(step)" :key="at">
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
