<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import AppButton from '@/ui/AppButton.vue'
import AppPanels from '@/ui/AppPanels.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { equals, ratioToString, servingsFactor, type Ratio } from '@/kitchen'
import PlanThisButton from '../planning/PlanThisButton.vue'
import RecipePlannedLine from '../planning/RecipePlannedLine.vue'
import AddToShoppingButton from '../shopping/AddToShoppingButton.vue'
import RecipeCookbooks from '../cookbook/RecipeCookbooks.vue'
import CookedThisButton from '../cookLog/CookedThisButton.vue'
import CookLogSection from '../cookLog/CookLogSection.vue'
import { useCookLog } from '../cookLog/useCookLog'
import { hasRunningTimer } from './cook/cookTimers'
import DeleteRecipe from './delete/DeleteRecipe.vue'
import DownloadRecipe from '../export/DownloadRecipe.vue'
import RecipePhotoArea from './photo/RecipePhotoArea.vue'
import RecipeFactsRow from './RecipeFactsRow.vue'
import RecipeFoodConflicts from './RecipeFoodConflicts.vue'
import ServingsStepper from './ServingsStepper.vue'
import IngredientAmount from './IngredientAmount.vue'
import { foodNote, ingredientLabel, ingredientShown, parseScale, scaleOptions, stepPieces, unitOptions, weightNote, type Ingredient, type Recipe } from './recipeView'
import { factorWords, servingsAt, servingsBase, servingsLabel } from './servings'
import { useRecipeView } from './useRecipeView'
import { useWakeLock } from './useWakeLock'

const props = defineProps<{ recipe: Recipe; offline?: boolean }>()

const { scale, units } = useRecipeView(props.recipe.id)
useWakeLock()
useCookLog(props.recipe.id, props.recipe.cookLog ?? null)
const timerRunning = hasRunningTimer(props.recipe.id, props.recipe.edits)

const plannedAgain = ref(0)

const factor = computed(() => parseScale(scale.value))

const base = computed(() => servingsBase(props.recipe.yield))
const servings = computed(() => (base.value ? servingsAt(base.value, factor.value) : null))

// A factor that none of the choices stands for leaves them all unselected and is told in words instead.
const choice = computed({
  get: () => scaleOptions.find((option) => equals(parseScale(option.value), factor.value))?.value,
  set: (value) => {
    if (value) scale.value = value
  },
})
const factorInWords = computed(() => (choice.value === undefined ? factorWords(factor.value) : null))

function setServings(wanted: Ratio) {
  scale.value = ratioToString(servingsFactor(base.value!, wanted))
}

const stepGroups = computed(() => {
  let before = 0
  return props.recipe.stepGroups.map((group) => {
    const start = before + 1
    before += group.steps.length
    return { ...group, start }
  })
})

const ingredients = computed(
  () => new Map(props.recipe.groups.flatMap((group) => group.ingredients).map((ingredient): [string, Ingredient] => [ingredient.id, ingredient])),
)

const hasEstimate = computed(
  () =>
    units.value === 'weight' &&
    props.recipe.groups.some((group) => group.ingredients.some((ingredient) => ingredientShown(ingredient, factor.value, units.value).estimate)),
)

const panels = [
  { value: 'ingredients', label: 'Ingredients' },
  { value: 'method', label: 'Method' },
  { value: 'notes', label: 'Notes', columnLabel: 'Context' },
]
</script>

<template>
  <div class="p-4 md:p-6">
    <RecipePhotoArea mode="view" :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" :offline="offline" />
    <div class="flex items-start justify-between gap-3">
      <div class="min-w-0">
        <h1 class="text-2xl font-semibold">{{ recipe.title }}</h1>
        <p v-if="recipe.source?.kind === 'assistant'" class="mt-1 break-words text-ink-muted" data-recipe-source data-recipe-source-assistant>
          Saved by an assistant{{ recipe.source.tokenName ? ` (token: ${recipe.source.tokenName})` : '' }}<template v-if="recipe.source.link">
            from
            <a :href="recipe.source.link.url" target="_blank" rel="noopener noreferrer" class="underline"
              >{{ recipe.source.link.host }}<span class="sr-only"> (opens in a new tab)</span></a
            ></template
          >
        </p>
        <p v-else-if="recipe.source?.kind === 'pasted'" class="mt-1 text-ink-muted" data-recipe-source>Imported from pasted text</p>
        <p v-else-if="recipe.source?.kind === 'file'" class="mt-1 break-all text-ink-muted" data-recipe-source>
          Imported from {{ recipe.source.fileName ? `the file ${recipe.source.fileName}` : 'a file' }}
        </p>
        <p v-else-if="recipe.source" class="mt-1 text-ink-muted" data-recipe-source>
          Imported from
          <a :href="recipe.source.url" target="_blank" rel="noopener noreferrer" class="underline"
            >{{ recipe.source.host }}<span class="sr-only"> (opens in a new tab)</span></a
          >
        </p>
      </div>
      <div class="flex items-start gap-2">
        <AppButton variant="quiet" label="History" :to="`/recipes/${recipe.id}/history`" />
        <AppButton variant="secondary" label="Edit" :to="`/recipes/${recipe.id}/edit`" />
        <DeleteRecipe
          :recipe-id="recipe.id"
          :title="recipe.title"
          :edits="recipe.edits"
          :kept="recipe.imported ? (recipe.imported.file ? 'file' : recipe.imported.pasted ? 'text' : 'page') : undefined"
          :offline="offline"
        />
      </div>
    </div>
    <div class="mt-3 flex flex-wrap items-start gap-3">
      <AppButton
        v-if="recipe.stepGroups.some((group) => group.steps.length > 0)"
        class="w-full sm:w-auto"
        label="Cook"
        :to="`/recipes/${recipe.id}/cook`"
      />
      <CookedThisButton :recipe-id="recipe.id" :scale="scale" :offline="offline" />
      <AddToShoppingButton :recipe="recipe" :scale="scale" :units="units" :offline="offline" />
      <PlanThisButton :recipe-id="recipe.id" :title="recipe.title" :scale="scale" :offline="offline" @planned="plannedAgain += 1" />
    </div>
    <RecipePlannedLine :recipe-id="recipe.id" :offline="offline" :refresh="plannedAgain" />
    <RecipeCookbooks :recipe-id="recipe.id" :title="recipe.title" :offline="offline" />
    <p v-if="timerRunning" class="mt-2" data-cook-timer-note>
      A cook mode timer is still running.
      <RouterLink :to="`/recipes/${recipe.id}/cook`" class="underline">Open cook mode</RouterLink>
      to see it.
    </p>
    <RecipeFactsRow :recipe="recipe" :factor="factor" />
    <div class="mt-2 mb-6 h-1 w-12 rounded-full bg-highlight" />
    <RecipeFoodConflicts :conflicts="recipe.foodConflicts" :household-avoids-foods="recipe.householdAvoidsFoods" />
    <AppPanels :panels="panels">
      <template #ingredients>
        <div class="mb-5 grid gap-3 sm:max-w-md">
          <ServingsStepper
            v-if="recipe.yield && servings"
            :label="servingsLabel(recipe.yield)"
            :servings="servings"
            @set="setServings"
          />
          <AppSegmentedControl v-model="choice" label="Scale" :options="scaleOptions" />
          <p v-if="factorInWords" class="text-sm text-ink-muted" data-scale-words>Scaled by {{ factorInWords }}</p>
          <AppSegmentedControl v-model="units" label="Units" :options="unitOptions" />
        </div>
        <p v-if="recipe.groups.every((group) => group.ingredients.length === 0)" class="text-ink-muted">
          This recipe has no ingredients.
        </p>
        <section
          v-for="group in recipe.groups"
          :key="group.id"
          :role="group.title ? 'group' : undefined"
          :aria-label="group.title || undefined"
          class="mb-5"
        >
          <h3 v-if="group.title" class="mb-2 font-semibold">{{ group.title }}</h3>
          <ul class="divide-y divide-line">
            <li
              v-for="ingredient in group.ingredients"
              :key="ingredient.id"
              data-ingredient
              :data-food-id="ingredient.knownFood?.id"
              :title="ingredient.knownFood ? foodNote(ingredient.knownFood) : undefined"
              :aria-describedby="ingredient.knownFood ? `food-${ingredient.id}` : undefined"
              class="flex gap-3 py-2"
            >
              <IngredientAmount data-amount class="w-28 shrink-0 font-medium tabular-nums" :ingredient="ingredient" :factor="factor" :units="units" />
              <span data-name>{{ ingredientLabel(ingredient) }}</span>
              <span v-if="ingredient.knownFood" :id="`food-${ingredient.id}`" class="sr-only">{{ foodNote(ingredient.knownFood) }}</span>
            </li>
          </ul>
        </section>
        <p v-if="hasEstimate" class="text-sm text-ink-muted" data-weight-note>{{ weightNote }}</p>
      </template>
      <template #method>
        <p v-if="recipe.stepGroups.every((group) => group.steps.length === 0)" class="text-ink-muted">
          This recipe has no steps.
        </p>
        <section v-for="group in stepGroups" :key="group.id" class="mb-5">
          <h3 v-if="group.title" class="mb-2 font-semibold">{{ group.title }}</h3>
          <ol :start="group.start" class="list-decimal space-y-3 pl-5">
            <li v-for="step in group.steps" :key="step.id">
              <template v-for="(piece, at) in stepPieces(step)" :key="at">
                <span
                  v-if="piece.lineId && ingredients.has(piece.lineId)"
                  data-step-link
                  class="rounded-sm bg-sunken px-1 font-medium ring-1 ring-line"
                  :aria-describedby="`${step.id}-link-${at}`"
                  >{{ piece.text }}</span
                >
                <template v-else>{{ piece.text }}</template>
              </template>
            </li>
          </ol>
          <div hidden>
            <template v-for="step in group.steps" :key="step.id">
              <template v-for="(piece, at) in stepPieces(step)" :key="at">
                <span v-if="piece.lineId && ingredients.has(piece.lineId)" :id="`${step.id}-link-${at}`"
                  >Ingredient: {{ ingredients.get(piece.lineId)!.text }}</span
                >
              </template>
            </template>
          </div>
        </section>
      </template>
      <template #notes>
        <ol v-if="recipe.notes.length > 0" class="list-decimal space-y-3 pl-5" data-notes>
          <li v-for="(note, at) in recipe.notes" :key="at" class="whitespace-pre-line">{{ note }}</li>
        </ol>
        <p v-else class="text-ink-muted">No notes yet.</p>
      </template>
    </AppPanels>
    <CookLogSection :recipe-id="recipe.id" :scale="scale" :offline="offline" />
    <DownloadRecipe :recipe-id="recipe.id" :offline="offline" />
  </div>
</template>
