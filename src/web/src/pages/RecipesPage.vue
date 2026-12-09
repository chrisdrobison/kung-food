<script setup lang="ts">
import { RouterLink } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeThumbnail from '@/features/recipe/photo/RecipeThumbnail.vue'
import { takeListNotice } from '@/features/recipe/listNotice'
import { useRecipeList } from '@/features/recipe/useRecipes'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const { status, data: recipes, failure, fromCache, retry } = useRecipeList()
const notice = takeListNotice()
const household = useHouseholdStore()
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">Recipes</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <AppAlert v-if="notice" tone="good" class="mt-4 sm:max-w-xl" data-list-notice>{{ notice }}</AppAlert>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading recipes…</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your recipes">{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <div v-else-if="recipes?.length === 0" class="mt-4 space-y-3 sm:max-w-xl">
      <p class="text-ink-muted">No recipes yet. Add the first one for your household.</p>
      <div class="flex flex-wrap gap-3">
        <AppButton label="Add a recipe" to="/recipes/new" />
        <AppButton variant="secondary" label="Import from a web address" to="/recipes/import" />
      </div>
    </div>

    <div v-else class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert v-if="fromCache" tone="caution">Showing the recipes saved on this device. You may be offline.</AppAlert>
      <div class="flex flex-wrap gap-3">
        <AppButton variant="secondary" label="Add a recipe" to="/recipes/new" />
        <AppButton variant="secondary" label="Import from a web address" to="/recipes/import" />
      </div>
      <ul class="grid gap-3">
        <li v-for="recipe in recipes" :key="recipe.id">
          <RouterLink
            :to="`/recipes/${recipe.id}`"
            class="flex min-h-11 items-center gap-3 rounded-lg border border-line bg-surface p-3 text-lg font-semibold"
          >
            <RecipeThumbnail :household-id="household.householdId" :recipe-id="recipe.id" :photo="recipe.photo" />
            <span class="min-w-0 break-words">{{ recipe.title }}</span>
          </RouterLink>
        </li>
      </ul>
    </div>
  </div>
</template>
