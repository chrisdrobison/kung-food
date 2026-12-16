<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { todayLocal } from '@/features/cookLog/cookLog'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useOnline } from '@/features/export/useOnline'
import { fitWords, useSoonWords } from '@/features/pantry/pantryFit'
import { useRecipeFit } from '@/features/pantry/useRecipeFit'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppPanels from '@/ui/AppPanels.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import PlanThisButton from '../planning/PlanThisButton.vue'
import RecipePlannedLine from '../planning/RecipePlannedLine.vue'
import AddToShoppingButton from '../shopping/AddToShoppingButton.vue'
import RecipeCookbooks from '../cookbook/RecipeCookbooks.vue'
import CookedThisButton from '../cookLog/CookedThisButton.vue'
import CookLogSection from '../cookLog/CookLogSection.vue'
import { useCookLog } from '../cookLog/useCookLog'
import { hasRunningTimer } from './cook/cookTimers'
import DeleteRecipe from './delete/DeleteRecipe.vue'
import { recipeExportAddress } from '../export/exportAddress'
import RecipePhotoArea from './photo/RecipePhotoArea.vue'
import RecipeFactsRow from './RecipeFactsRow.vue'
import RecipeFoodConflicts from './RecipeFoodConflicts.vue'
import RecipeTags from './RecipeTags.vue'
import RecipeScale from './RecipeScale.vue'
import IngredientAmount from './IngredientAmount.vue'
import { foodNote, ingredientLabel, ingredientShown, parseScale, stepPieces, unitOptions, weightNote, weightUnitOptions, type Ingredient, type Recipe } from './recipeView'
import { useRecipeView } from './useRecipeView'
import { useWakeLock } from './useWakeLock'

const props = defineProps<{ recipe: Recipe; offline?: boolean }>()

const { scale, units, weightUnit } = useRecipeView(props.recipe.id)
useWakeLock()
useCookLog(props.recipe.id, props.recipe.cookLog ?? null)
const timerRunning = hasRunningTimer(props.recipe.id, props.recipe.edits)

const plannedAgain = ref(0)

const factor = computed(() => parseScale(scale.value))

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
  { value: 'method', label: 'Method' },
  ...(props.recipe.notes.length > 0 ? [{ value: 'notes', label: 'Notes', under: 'method' }] : []),
])

const household = useHouseholdStore()
const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const offlineNeeds = 'recipe-offline-needs'

const fit = useRecipeFit(props.recipe.id, blocked)
const useSoon = computed(() => (fit.value ? useSoonWords(fit.value, todayLocal()) : ''))
const fitOfLine = computed(() => new Map(fit.value?.lines.map((line) => [line.lineId, line])))
const markOf = (lineId: string) => {
  const mark = fitOfLine.value.get(lineId)?.fit
  return mark === 'Staple' ? undefined : mark
}
const markLabels: Record<string, string> = { ToBuy: 'To buy', Substitute: 'Substitute', Unrecognised: 'Check' }
const substituteOf = (lineId: string) => fitOfLine.value.get(lineId)?.substitute ?? undefined

const deleting = ref<InstanceType<typeof DeleteRecipe> | null>(null)
const cookbooks = ref<InstanceType<typeof RecipeCookbooks> | null>(null)
const cookbooksOpen = ref(false)

const menu = computed<MenuItem[]>(() => {
  const address = household.householdId ? recipeExportAddress(household.householdId, props.recipe.id) : null
  const items: MenuItem[] = [{ label: 'Edit', icon: 'lucide:pencil', to: `/recipes/${props.recipe.id}/edit`, data: { 'data-recipe-edit': '' } }]
  if (!props.offline && cookbooks.value?.loaded) items.push({ label: 'Cookbooks', icon: 'lucide:book-open', data: { 'data-recipe-cookbooks-open': '' }, onSelect: () => (cookbooksOpen.value = true) })
  items.push({ label: 'History', icon: 'lucide:history', to: `/recipes/${props.recipe.id}/history`, data: { 'data-recipe-history': '' } })
  if (address)
    items.push({
      label: 'Download',
      icon: 'lucide:download',
      to: blocked.value ? undefined : address,
      external: true,
      download: true,
      disabled: blocked.value,
      data: { 'data-download-recipe': '' },
    })
  items.push({ label: 'Delete', icon: 'lucide:trash-2', danger: true, disabled: blocked.value, data: { 'data-recipe-delete': '' }, onSelect: () => deleting.value?.ask() })
  return items
})
</script>

<template>
  <div class="p-4 md:p-6">
    <header class="grid grid-cols-[minmax(0,1fr)_auto] sm:grid-rows-[auto_1fr]" data-recipe-header>
      <div class="min-w-0 space-y-2 sm:row-start-1">
        <h1 class="text-2xl font-semibold break-words">{{ recipe.title }}</h1>
        <p v-if="recipe.source?.kind === 'assistant'" class="break-words text-ink-muted" data-recipe-source data-recipe-source-assistant>
          Saved by an assistant{{ recipe.source.tokenName ? ` (token: ${recipe.source.tokenName})` : ''
          }}<template v-if="recipe.source.link">
            from
            <a :href="recipe.source.link.url" target="_blank" rel="noopener noreferrer" class="inline-flex min-h-(--kf-hit) items-center [overflow-wrap:anywhere] underline">{{ recipe.source.link.host }}<span class="sr-only"> (opens in a new tab)</span></a></template
          >
        </p>
        <p v-else-if="recipe.source?.kind === 'page'" class="text-ink-muted" data-recipe-source>
          Imported from
          <a :href="recipe.source.url" target="_blank" rel="noopener noreferrer" class="inline-flex min-h-(--kf-hit) items-center [overflow-wrap:anywhere] underline">{{ recipe.source.host }}<span class="sr-only"> (opens in a new tab)</span></a>
        </p>
        <RecipeFactsRow :recipe="recipe" :factor="factor" />
      </div>
      <RecipePhotoArea mode="view" :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" :offline="offline" class="ml-4 sm:col-start-2 sm:row-span-2 sm:row-start-1" />
      <div class="col-span-2 min-w-0 sm:col-span-1 sm:row-start-2" data-recipe-rest>
        <RecipeFoodConflicts class="mt-3" :conflicts="recipe.foodConflicts" :household-avoids-foods="recipe.householdAvoidsFoods" />
        <div class="mt-3 flex flex-wrap items-center gap-2">
          <AppButton v-if="recipe.stepGroups.some((group) => group.steps.length > 0)" class="max-sm:order-1 max-sm:flex-1" label="Cook" :to="`/recipes/${recipe.id}/cook`" />
          <div class="flex flex-wrap items-center gap-2 max-sm:order-3 max-sm:basis-full sm:contents">
            <PlanThisButton label="Plan" :recipe-id="recipe.id" :title="recipe.title" :scale="scale" :offline="offline" :describedby="offlineNeeds" @planned="plannedAgain += 1" />
            <AddToShoppingButton label="Add to shopping" :recipe="recipe" :scale="scale" :units="units" :weight-unit="weightUnit" :offline="offline" :describedby="offlineNeeds" :fit="fit" />
            <CookedThisButton label="Cooked this" :recipe-id="recipe.id" :scale="scale" :offline="offline" :describedby="offlineNeeds" />
          </div>
          <span class="max-sm:order-2"><AppMenu label="More for this recipe" :items="menu" /></span>
        </div>
        <p v-if="blocked" :id="offlineNeeds" class="mt-2 text-sm text-ink-muted" data-offline-needs>These need a connection: plan, shopping, cooked, download and delete.</p>
        <p v-if="timerRunning" class="mt-2" data-cook-timer-note>
          A cook mode timer is still running.
          <RouterLink :to="`/recipes/${recipe.id}/cook`" class="inline-flex min-h-(--kf-hit) items-center underline">Open cook mode</RouterLink>
          to see it.
        </p>
        <RecipePlannedLine :recipe-id="recipe.id" :offline="offline" :refresh="plannedAgain" />
        <RecipeCookbooks ref="cookbooks" v-model:open="cookbooksOpen" :recipe-id="recipe.id" :title="recipe.title" :offline="offline" />
        <RecipeTags class="mt-3" :tags="recipe.tags" />
      </div>
    </header>
    <DeleteRecipe
      ref="deleting"
      :recipe-id="recipe.id"
      :title="recipe.title"
      :edits="recipe.edits"
      :kept="recipe.imported ? (recipe.imported.file ? 'file' : recipe.imported.pasted ? 'text' : 'page') : undefined"
    />
    <AppPanels :panels="panels" columns="20rem minmax(0, 1fr)" class="mt-6">
      <template #ingredients>
        <div class="mb-5 grid gap-3">
          <RecipeScale v-model="scale" :recipe-yield="recipe.yield" />
          <div class="flex items-center gap-1">
            <AppSegmentedControl v-model="units" class="min-w-0 flex-1" label="Units" :options="unitOptions" />
            <AppInfo v-if="hasEstimate" label="About estimated weights"
              ><p data-weight-note>{{ weightNote }}</p></AppInfo
            >
          </div>
          <AppSegmentedControl v-if="units === 'weight'" v-model="weightUnit" label="Weight in" :options="weightUnitOptions" />
        </div>
        <div v-if="fit" class="mb-3">
          <div class="flex items-center gap-1">
            <p class="min-w-0 font-medium" data-fit-words>{{ fitWords(fit) }}</p>
            <AppInfo label="About the pantry marks"
              ><p>Check means the food list does not know this line. Substitute means something in your pantry can stand in. It skips the foods your eaters do not eat, but not foods made from them. Spices, oils and baking staples are marked only when your pantry says they are out.</p></AppInfo
            >
          </div>
          <p v-if="useSoon" class="text-sm text-ink-muted" data-use-soon>{{ useSoon }}</p>
        </div>
        <section v-for="group in recipe.groups" :key="group.id" :role="group.title ? 'group' : undefined" :aria-label="group.title || undefined" class="mb-5">
          <h3 v-if="group.title" class="mb-2 font-semibold">{{ group.title }}</h3>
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
              <IngredientAmount data-amount class="w-28 shrink-0 font-medium tabular-nums" :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" />
              <span data-name class="min-w-0 flex-1">{{ ingredientLabel(ingredient) }}</span>
              <span v-if="markOf(ingredient.id)" data-fit-mark :data-fit="markOf(ingredient.id)" class="inline-flex h-6 shrink-0 items-center text-sm text-ink-muted">
                <template v-if="markOf(ingredient.id) === 'OnHand'"
                  ><AppIcon name="lucide:check" class="size-4" aria-hidden="true" /><span class="sr-only">In the pantry</span></template
                >
                <template v-else>{{ markLabels[markOf(ingredient.id)!] }}</template>
              </span>
              <span v-if="substituteOf(ingredient.id)" data-fit-substitute class="basis-full pl-31 text-sm text-ink-muted">{{ substituteOf(ingredient.id) }}</span>
              <span v-if="ingredient.knownFood" :id="`food-${ingredient.id}`" class="sr-only">{{ foodNote(ingredient.knownFood) }}</span>
            </li>
          </ul>
        </section>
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
    </AppPanels>
    <CookLogSection :recipe-id="recipe.id" :scale="scale" :offline="offline" />
  </div>
</template>
