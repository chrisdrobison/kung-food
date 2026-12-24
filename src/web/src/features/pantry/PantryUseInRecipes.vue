<script setup lang="ts">
import { RouterLink } from 'vue-router'
import { computed, ref, shallowRef, watch } from 'vue'
import type { PantryStockRecipeItem } from '@/api'
import MealPicture from '@/features/planning/MealPicture.vue'
import { formatMinutes } from '@/features/recipe/servings'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import { formatFitWords } from './pantryFit'
import { loadStockRecipes } from './pantrySource'

const props = defineProps<{
  stockId: string
  /** The item's food: another one has other recipes. */
  foodId: string | null
}>()

const shownFirst = 3
const recipes = shallowRef<PantryStockRecipeItem[] | null>(null)
const failed = ref(false)
const all = ref(false)
let latest = 0

async function read() {
  const mine = ++latest
  recipes.value = null
  failed.value = false
  try {
    const answer = await loadStockRecipes(props.stockId)
    if (mine === latest) recipes.value = answer.recipes
  } catch {
    if (mine === latest) failed.value = true
  }
}

watch(() => [props.stockId, props.foodId].join(), read, { immediate: true })

const shown = computed(() => (all.value ? (recipes.value ?? []) : (recipes.value ?? []).slice(0, shownFirst)))
const describe = (recipe: PantryStockRecipeItem) =>
  [recipe.totalMinutes == null ? '' : formatMinutes(Number(recipe.totalMinutes)), formatFitWords(recipe)].filter(Boolean).join(' · ')
</script>

<template>
  <section data-pantry-use-in>
    <h3 class="mb-1.5 font-sans text-sm font-semibold">Use it in</h3>
    <div v-if="failed" class="flex flex-wrap items-center gap-x-3 gap-y-1" data-pantry-recipes-failed>
      <p class="text-ink-muted">Could not read the recipes.</p>
      <AppButton variant="quiet" label="Try again" @click="read" />
    </div>
    <p v-else-if="recipes && recipes.length === 0" class="text-ink-muted" data-pantry-recipes-none>No recipe uses it.</p>
    <template v-else-if="recipes">
      <ul>
        <li v-for="recipe in shown" :key="recipe.id" class="border-t border-line">
          <RouterLink :to="`/recipes/${recipe.id}`" class="flex items-center gap-3 py-2 text-ink" data-pantry-recipe :data-recipe-id="recipe.id">
            <span class="h-12.5 w-16 shrink-0 overflow-hidden rounded-[9px]">
              <MealPicture :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" />
            </span>
            <span class="min-w-0 flex-1 leading-snug">
              <span class="block text-[0.9375rem] font-semibold break-words" data-pantry-recipe-title>{{ recipe.title }}</span>
              <span class="block text-sm text-ink-muted" data-pantry-recipe-needs>{{ describe(recipe) }}</span>
            </span>
            <AppIcon name="lucide:chevron-right" class="size-5 shrink-0 text-ink-muted" aria-hidden="true" />
          </RouterLink>
        </li>
      </ul>
      <AppButton v-if="recipes.length > shown.length" variant="quiet" class="-ml-3.5" label="Show more" data-pantry-more-recipes @click="all = true" />
    </template>
  </section>
</template>
