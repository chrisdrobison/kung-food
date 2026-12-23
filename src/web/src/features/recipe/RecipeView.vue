<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useOnline } from '@/features/export/useOnline'
import { useRecipeFit } from '@/features/pantry/useRecipeFit'
import AppButton from '@/ui/AppButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import PlanThisButton from '../planning/PlanThisButton.vue'
import RecipePlannedLine from '../planning/RecipePlannedLine.vue'
import AddToShoppingButton from '../shopping/AddToShoppingButton.vue'
import RecipeCookbooks from '../cookbook/RecipeCookbooks.vue'
import CookedThisButton from '../cookLog/CookedThisButton.vue'
import CookLogSection from '../cookLog/CookLogSection.vue'
import { useCookLog } from '../cookLog/useCookLog'
import RecipeConversations from '../recipeComments/RecipeConversations.vue'
import { hasRunningTimer } from './cook/cookTimers'
import DeleteRecipe from './delete/DeleteRecipe.vue'
import { buildRecipeExportAddress } from '../export/exportAddress'
import RecipePhotoArea from './photo/RecipePhotoArea.vue'
import RecipeFactsRow from './RecipeFactsRow.vue'
import RecipeFoodConflicts from './RecipeFoodConflicts.vue'
import RecipeTags from './RecipeTags.vue'
import RecipeCopiedFromLine from './RecipeCopiedFromLine.vue'
import RecipeSourceLine from './RecipeSourceLine.vue'
import RecipePanels from './RecipePanels.vue'
import { buildRecipePrintAddress } from './printAddress'
import { isScale, parseScale, type Recipe } from './recipeModel'
import { useRecipeViewSettings } from './useRecipeViewSettings'
import { useWakeLock } from './useWakeLock'

const props = defineProps<{ recipe: Recipe; offline?: boolean }>()
defineEmits<{ corrected: [] }>()

const { scale, units, weightUnit } = useRecipeViewSettings(props.recipe.id)

const route = useRoute()
const router = useRouter()
if (route.query.scale !== undefined) {
  if (isScale(route.query.scale)) scale.value = route.query.scale
  void router.replace({ query: { ...route.query, scale: undefined } })
}

useWakeLock()
useCookLog(props.recipe.id, props.recipe.cookLog ?? null)
const timerRunning = hasRunningTimer(props.recipe.id, props.recipe.edits)

const plannedAgain = ref(0)

const factor = computed(() => parseScale(scale.value))

const household = useHouseholdStore()
const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const offlineNeeds = 'recipe-offline-needs'

const fit = useRecipeFit(props.recipe.id, blocked)

const deleting = ref<InstanceType<typeof DeleteRecipe> | null>(null)
const cookbooks = ref<InstanceType<typeof RecipeCookbooks> | null>(null)
const cookbooksOpen = ref(false)

const menu = computed<MenuItem[]>(() => {
  const address = household.householdId ? buildRecipeExportAddress(household.householdId, props.recipe.id) : null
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
  const householdId = household.householdId
  if (householdId)
    items.push({
      label: 'Print',
      icon: 'lucide:printer',
      disabled: blocked.value,
      data: { 'data-recipe-print': '' },
      onSelect: () => window.open(buildRecipePrintAddress(householdId, props.recipe.id, scale.value, units.value, weightUnit.value), '_blank'),
    })
  items.push({ label: 'Delete', icon: 'lucide:trash-2', danger: true, disabled: blocked.value, data: { 'data-recipe-delete': '' }, onSelect: () => deleting.value?.ask() })
  return items
})
</script>

<template>
  <div class="p-4 md:p-6">
    <header class="grid grid-cols-[minmax(0,1fr)_auto] sm:grid-rows-[auto_1fr]" data-recipe-header>
      <div class="min-w-0 space-y-2 sm:row-start-1">
        <h1 class="text-title font-semibold break-words">{{ recipe.title }}</h1>
        <RecipeCopiedFromLine :copied-from="recipe.copiedFrom" />
        <RecipeSourceLine :source="recipe.source" />
        <RecipeFactsRow :recipe="recipe" :factor="factor" />
      </div>
      <RecipePhotoArea mode="view" :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" :offline="offline" class="ml-4 sm:col-start-2 sm:row-span-2 sm:row-start-1" />
      <div class="col-span-2 min-w-0 sm:col-span-1 sm:row-start-2" data-recipe-rest>
        <RecipeFoodConflicts class="mt-3" :conflicts="recipe.foodConflicts" />
        <div class="mt-3 flex flex-wrap items-center gap-2">
          <AppButton v-if="recipe.stepGroups.some((group) => group.steps.length > 0)" class="max-sm:order-1 max-sm:flex-1" label="Cook" :to="`/recipes/${recipe.id}/cook`" />
          <div class="flex flex-wrap items-center gap-2 max-sm:order-3 max-sm:basis-full sm:contents">
            <PlanThisButton label="Plan" :recipe-id="recipe.id" :title="recipe.title" :scale="scale" :offline="offline" :describedby="offlineNeeds" @planned="plannedAgain += 1" />
            <AddToShoppingButton label="Add to shopping" :recipe="recipe" :scale="scale" :units="units" :weight-unit="weightUnit" :offline="offline" :describedby="offlineNeeds" :fit="fit" />
            <CookedThisButton label="Cooked this" :recipe-id="recipe.id" :scale="scale" :offline="offline" :describedby="offlineNeeds" />
          </div>
          <span class="max-sm:order-2"><AppMenu label="More for this recipe" :items="menu" /></span>
        </div>
        <p v-if="blocked" :id="offlineNeeds" class="mt-2 text-sm text-ink-muted" data-offline-needs>These need a connection: plan, shopping, cooked, download, print and delete.</p>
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
    <RecipePanels v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" :recipe="recipe" :fit="fit" :correct-weights="!blocked" class="mt-6" @corrected="$emit('corrected')" />
    <CookLogSection :recipe-id="recipe.id" :scale="scale" :offline="offline" />
    <RecipeConversations :recipe-id="recipe.id" :offline="offline" />
  </div>
</template>
