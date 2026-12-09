<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import RecipeView from '@/features/recipe/RecipeView.vue'
import { useRecipe } from '@/features/recipe/useRecipes'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const route = useRoute()
const { status, data: recipe, failure, fromCache, retry } = useRecipe(String(route.params.recipeId))
const notFound = computed(() => failure.value?.kind === 'notFound')
</script>

<template>
  <div v-if="status === 'ready' && recipe">
    <AppAlert v-if="fromCache" tone="caution" class="m-4 md:mx-6">
      Showing the copy saved on this device. You may be offline.
    </AppAlert>
    <RecipeView :key="recipe.id" :recipe="recipe" :offline="fromCache" />
  </div>
  <div v-else class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">{{ notFound ? 'Recipe not found' : status === 'loading' ? 'Loading recipe…' : 'Could not load the recipe' }}</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <p v-if="notFound" class="mt-4 text-ink-muted">There is no recipe at this address.</p>
    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert>{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
  </div>
</template>
