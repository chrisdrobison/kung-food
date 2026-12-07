<script setup lang="ts">
import AppPanels from '@/ui/AppPanels.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { ingredientAmount, parseScale, scaleOptions, unitOptions, type Recipe } from './recipeView'
import { useRecipeView } from './useRecipeView'
import { useWakeLock } from './useWakeLock'

const props = defineProps<{ recipe: Recipe }>()

const { scale, units } = useRecipeView(props.recipe.id)
useWakeLock()

const panels = [
  { value: 'ingredients', label: 'Ingredients' },
  { value: 'method', label: 'Method' },
  { value: 'notes', label: 'Notes', columnLabel: 'Context' },
]
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">{{ recipe.title }}</h1>
    <div class="mt-2 mb-3 h-1 w-12 rounded-full bg-highlight" />
    <p class="mb-6 text-ink-muted">{{ recipe.summary }}</p>
    <AppPanels :panels="panels">
      <template #ingredients>
        <div class="mb-5 grid gap-3 sm:max-w-md">
          <AppSegmentedControl v-model="scale" label="Scale" :options="scaleOptions" />
          <AppSegmentedControl v-model="units" label="Units" :options="unitOptions" />
        </div>
        <section v-for="group in recipe.groups" :key="group.title" class="mb-5">
          <h3 class="mb-2 font-semibold">{{ group.title }}</h3>
          <ul class="divide-y divide-line">
            <li v-for="ingredient in group.ingredients" :key="ingredient.name" data-ingredient class="flex gap-3 py-2">
              <span data-amount class="w-28 shrink-0 font-medium tabular-nums">
                {{ ingredientAmount(ingredient, parseScale(scale), units) }}
              </span>
              <span data-name>{{ ingredient.name }}</span>
            </li>
          </ul>
        </section>
      </template>
      <template #method>
        <ol class="list-decimal space-y-3 pl-5">
          <li v-for="step in recipe.method" :key="step">{{ step }}</li>
        </ol>
      </template>
      <template #notes>
        <ul class="list-disc space-y-2 pl-5 text-ink-muted">
          <li v-for="note in recipe.notes" :key="note">{{ note }}</li>
        </ul>
      </template>
    </AppPanels>
  </div>
</template>
