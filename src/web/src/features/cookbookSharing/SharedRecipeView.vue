<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeFactsRow from '@/features/recipe/RecipeFactsRow.vue'
import RecipeFoodConflicts from '@/features/recipe/RecipeFoodConflicts.vue'
import RecipePanels from '@/features/recipe/RecipePanels.vue'
import RecipeSourceLine from '@/features/recipe/RecipeSourceLine.vue'
import { type Recipe, type UnitView, type WeightUnit, parseScale } from '@/features/recipe/recipeView'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import SharedRecipePhoto from './SharedRecipePhoto.vue'

defineProps<{ recipe: Recipe; cookbook: { id: string; name: string; householdName: string; role: 'Viewer' | 'Editor' } }>()

const household = useHouseholdStore()

// The choices last only while the page is open: nothing of a shared recipe is kept on this device.
const scale = ref('1')
const units = ref<UnitView>('us')
const weightUnit = ref<WeightUnit>('g')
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
        <RecipeSourceLine :source="recipe.source" />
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
        <AppButton
          v-if="cookbook.role === 'Editor'"
          class="mt-3"
          variant="secondary"
          label="Edit"
          icon="lucide:pencil"
          :to="{ name: 'shared-recipe-edit', params: { cookbookId: cookbook.id, recipeId: recipe.id } }"
          data-shared-recipe-edit
        />
        <RecipeFoodConflicts class="mt-3" :conflicts="recipe.foodConflicts" :household-avoids-foods="recipe.householdAvoidsFoods" />
      </div>
    </header>
    <RecipePanels v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" :recipe="recipe" class="mt-6" />
  </div>
</template>
