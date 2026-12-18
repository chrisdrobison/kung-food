<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import RecipeLoader from '@/features/recipe/RecipeLoader.vue'

const route = useRoute()
const recipeId = computed(() => String(route.params.recipeId))
</script>

<template>
  <RecipeLoader :key="recipeId" :recipe-id="recipeId" />
</template>
