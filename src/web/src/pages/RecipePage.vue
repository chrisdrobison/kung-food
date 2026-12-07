<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import RecipeView from '@/features/recipe/RecipeView.vue'
import { findRecipe } from '@/features/recipe/recipes'

const route = useRoute()
const recipe = computed(() => findRecipe(String(route.params.recipeId)))
</script>

<template>
  <RecipeView v-if="recipe" :key="recipe.id" :recipe="recipe" />
  <div v-else class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">Recipe not found</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <p class="mt-4 text-ink-muted">There is no recipe at this address.</p>
  </div>
</template>
