<script setup lang="ts">
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeThumbnail from '@/features/recipe/photo/RecipeThumbnail.vue'
import type { RecipePhotoDetail } from '@/api'

/** A dish's photo, or the drawn cover when it has none or its recipe is gone. */
defineProps<{ recipeId: string; title: string; photo?: RecipePhotoDetail | null }>()
const household = useHouseholdStore()
</script>

<template>
  <RecipeThumbnail :household-id="household.householdId" :recipe-id="recipeId" :title="title" :photo="photo" data-menu-dish-picture />
</template>
