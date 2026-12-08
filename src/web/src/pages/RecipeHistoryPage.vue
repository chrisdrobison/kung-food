<script setup lang="ts">
import RecipeHistory from '@/features/recipe/history/RecipeHistory.vue'

defineProps<{ recipeId: string }>()
</script>

<template>
  <RecipeHistory :key="recipeId" :recipe-id="recipeId" />
</template>
