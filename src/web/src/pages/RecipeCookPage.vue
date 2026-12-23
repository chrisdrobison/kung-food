<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import CookMode from '@/features/recipe/cook/CookMode.vue'
import { useRecipeRead } from '@/features/recipe/useRecipes'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const route = useRoute()
const recipeId = String(route.params.recipeId)
const { status, data: recipe, failure, fromCache, retry } = useRecipeRead(recipeId)
const notFound = computed(() => failure.value?.kind === 'notFound')
const hasSteps = computed(() => recipe.value?.stepGroups.some((group) => group.steps.length > 0) ?? false)
</script>

<template>
  <CookMode v-if="status === 'ready' && recipe && hasSteps" :key="recipe.id" :recipe="recipe" :offline="fromCache" />
  <div v-else class="p-4 md:p-6">
    <h1 class="text-title font-semibold">
      {{
        status === 'ready'
          ? 'Nothing to cook yet'
          : notFound
            ? 'Recipe not found'
            : status === 'loading'
              ? 'Loading recipe…'
              : 'Could not load the recipe'
      }}
    </h1>
    <div v-if="status === 'failed' && !notFound" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert>{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
    <div v-if="status !== 'loading'" class="mt-4">
      <AppButton
        variant="secondary"
        :label="notFound ? 'Back to recipes' : 'Back to the recipe'"
        :to="notFound ? '/recipes' : `/recipes/${recipeId}`"
      />
    </div>
  </div>
</template>
