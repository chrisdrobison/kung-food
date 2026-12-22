<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { failureMessage } from '@/features/cookbook/cookbookSource'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeFactsRow from '@/features/recipe/RecipeFactsRow.vue'
import RecipeFoodConflicts from '@/features/recipe/RecipeFoodConflicts.vue'
import RecipePanels from '@/features/recipe/RecipePanels.vue'
import RecipeSourceLine from '@/features/recipe/RecipeSourceLine.vue'
import { failureOf } from '@/features/recipe/recipeSource'
import { type Recipe, type UnitView, type WeightUnit, parseScale } from '@/features/recipe/recipeView'
import { lastUnits } from '@/features/recipe/useRecipeView'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { saveCopyOf } from './cookbookSharingSource'
import { saveCopyInfo, saveCopyLabel } from './sharingWords'
import SharedRecipePhoto from './SharedRecipePhoto.vue'
import SharedRecipeComments from '../recipeComments/SharedRecipeComments.vue'

const props = defineProps<{ recipe: Recipe; cookbook: { id: string; name: string; householdName: string; role: 'Viewer' | 'Commenter' | 'Editor' } }>()

const household = useHouseholdStore()
const router = useRouter()

const saving = ref(false)
const problem = ref<string | null>(null)

async function saveCopy() {
  if (saving.value) return
  saving.value = true
  problem.value = null
  try {
    const copy = await saveCopyOf(props.cookbook.id, props.recipe.id)
    await router.push(`/recipes/${copy.id}`)
  } catch (error) {
    problem.value = failureMessage(failureOf(error))
  } finally {
    saving.value = false
  }
}

// The choices last only while the page is open: nothing of a shared recipe is kept on this device.
const scale = ref('1')
const start = lastUnits()
const units = ref<UnitView>(start.units)
const weightUnit = ref<WeightUnit>(start.weightUnit)
</script>

<template>
  <div class="p-4 md:p-6" data-shared-recipe-page>
    <RouterLink :to="`/cookbooks/shared/${cookbook.id}`" class="inline-flex min-h-(--kf-target) items-center gap-1 text-sm text-ink-muted underline" data-shared-back>
      <AppIcon name="lucide:chevron-left" class="size-4" aria-hidden="true" /><span class="break-words">{{ cookbook.name }}</span>
    </RouterLink>
    <header class="grid grid-cols-[minmax(0,1fr)_auto] sm:grid-rows-[auto_1fr]" data-recipe-header>
      <div class="min-w-0 space-y-2 sm:row-start-1">
        <h1 tabindex="-1" class="text-2xl font-semibold break-words outline-none">{{ recipe.title }}</h1>
        <p class="text-ink-muted break-words" data-shared-from>From {{ cookbook.householdName }}</p>
        <RecipeSourceLine :source="recipe.source?.kind === 'file' ? { kind: 'file', fileName: recipe.source.fileName } : recipe.source" />
        <RecipeFactsRow :recipe="recipe" :factor="parseScale(scale)" />
      </div>
      <SharedRecipePhoto
        class="ml-4 sm:col-start-2 sm:row-span-2 sm:row-start-1"
        :household-id="household.householdId"
        :cookbook-id="cookbook.id"
        :recipe-id="recipe.id"
        :title="recipe.title"
        :photo="recipe.photo"
      />
      <div class="col-span-2 min-w-0 sm:col-span-1 sm:row-start-2" data-recipe-rest>
        <div class="mt-3 flex flex-wrap items-center gap-2" data-shared-recipe-actions>
          <AppButton
            v-if="cookbook.role === 'Editor'"
            variant="secondary"
            label="Edit"
            icon="lucide:pencil"
            :to="{ name: 'shared-recipe-edit', params: { cookbookId: cookbook.id, recipeId: recipe.id } }"
            data-shared-recipe-edit
          />
          <AppButton variant="secondary" :label="saveCopyLabel" icon="lucide:copy" :loading="saving" data-shared-recipe-copy @click="saveCopy" />
          <AppInfo label="About saving a copy"><p>{{ saveCopyInfo }}</p></AppInfo>
        </div>
        <AppAlert v-if="problem" class="mt-3 sm:max-w-xl" data-shared-recipe-copy-problem>{{ problem }}</AppAlert>
        <RecipeFoodConflicts class="mt-3" :conflicts="recipe.foodConflicts" />
      </div>
    </header>
    <RecipePanels v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" :recipe="recipe" :link-recipes="false" :nutrition="false" class="mt-6" />
    <SharedRecipeComments :cookbook-id="cookbook.id" :recipe-id="recipe.id" :can-comment="cookbook.role !== 'Viewer'" />
  </div>
</template>
