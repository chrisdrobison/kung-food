<script setup lang="ts">
import { computed } from 'vue'
import RecipeEditor from '@/features/recipe/editor/RecipeEditor.vue'
import { useRecipeDetail } from '@/features/recipe/useRecipes'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const props = defineProps<{ recipeId: string }>()

const { status, data: recipe, failure, fromCache, retry } = useRecipeDetail(props.recipeId)
const notFound = computed(() => failure.value?.kind === 'notFound')
</script>

<template>
  <RecipeEditor v-if="status === 'ready' && recipe && !fromCache" :recipe="recipe" />
  <div v-else class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">
      {{ notFound ? 'Recipe not found' : status === 'loading' ? 'Loading recipe…' : 'Could not open the recipe for editing' }}
    </h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <p v-if="notFound" class="mt-4 text-ink-muted">There is no recipe at this address.</p>
    <div v-else-if="status === 'failed' || fromCache" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert v-if="fromCache" tone="caution">Editing needs a connection. Try again when you are back online.</AppAlert>
      <AppAlert v-else>{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
  </div>
</template>
