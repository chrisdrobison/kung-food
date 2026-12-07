<script setup lang="ts">
import { recipes } from '@/features/recipe/recipes'
import AppButton from '@/ui/AppButton.vue'
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">Recipes</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <ul class="mt-4 grid gap-3 sm:max-w-xl">
      <li v-for="recipe in recipes" :key="recipe.id" class="rounded-lg border border-line bg-surface p-4">
        <h2 class="text-lg font-semibold">{{ recipe.title }}</h2>
        <p class="mt-1 mb-3 text-ink-muted">{{ recipe.summary }}</p>
        <AppButton variant="secondary" :label="`Open ${recipe.title}`" :to="`/recipes/${recipe.id}`" />
      </li>
    </ul>
  </div>
</template>
