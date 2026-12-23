<script setup lang="ts">
import { computed } from 'vue'
import RecipeView from './RecipeView.vue'
import { useRecipeRead } from './useRecipes'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const props = defineProps<{ recipeId: string }>()
const { status, data: recipe, failure, fromCache, retry, reload } = useRecipeRead(props.recipeId)
const notFound = computed(() => failure.value?.kind === 'notFound')
</script>

<template>
  <div v-if="status === 'ready' && recipe">
    <AppAlert v-if="fromCache" tone="caution" class="m-4 md:mx-6">
      Showing the copy saved on this device. You may be offline.
    </AppAlert>
    <RecipeView :key="recipe.id" :recipe="recipe" :offline="fromCache" @corrected="reload" />
  </div>
  <div v-else class="p-4 md:p-6">
    <h1 class="text-title font-semibold">{{ notFound ? 'Recipe not found' : status === 'loading' ? 'Loading recipe…' : 'Could not load the recipe' }}</h1>
    <div v-if="status === 'failed' && !notFound" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert>{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
  </div>
</template>
