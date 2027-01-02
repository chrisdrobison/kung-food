<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { PlannedMealDetail } from '@/api'
import { getMealIcon, getMealName } from '@/features/planning/plannedMeals'
import AppIcon from '@/ui/AppIcon.vue'
import MealPicture from '@/features/planning/MealPicture.vue'
import MealWarnings from '@/features/planning/MealWarnings.vue'
import { describeMealLines } from './mealLines'

const props = defineProps<{ meal: PlannedMealDetail; label: string; more?: number }>()

const name = computed(() => getMealName(props.meal))
const to = computed(() => (props.meal.recipeId && !props.meal.recipeGone ? `/recipes/${props.meal.recipeId}` : undefined))
const lines = computed(() => describeMealLines(props.meal, props.more))
</script>

<template>
  <component :is="to ? RouterLink : 'div'" :to="to" class="flex min-w-0 flex-1 items-center gap-3.5 no-underline">
    <span class="block h-16 w-21 shrink-0 overflow-hidden rounded-[0.625rem]">
      <MealPicture v-if="meal.recipeId" :recipe-id="meal.recipeId" :title="name" :photo="meal.photo" />
      <span v-else class="flex size-full items-center justify-center bg-tint text-ink-muted"><AppIcon :name="getMealIcon(meal)" class="size-6" aria-hidden="true" /></span>
    </span>
    <span class="min-w-0 flex-1">
      <span class="block text-sm text-ink-muted">{{ label }}</span>
      <span class="block font-semibold break-words">{{ name }}</span>
      <span v-for="line in lines" :key="line" class="block text-sm break-words text-ink-muted">{{ line }}</span>
      <MealWarnings :conflicts="meal.foodConflicts" />
    </span>
  </component>
</template>
