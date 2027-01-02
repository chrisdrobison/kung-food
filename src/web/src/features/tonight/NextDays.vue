<script setup lang="ts">
import { RouterLink } from 'vue-router'
import { getMealIcon, getMealName } from '@/features/planning/plannedMeals'
import { formatDayInWords, formatShortDay } from '@/shared/weekDates'
import AppIcon from '@/ui/AppIcon.vue'
import MealPicture from '@/features/planning/MealPicture.vue'
import MealRow from './MealRow.vue'
import MealWarnings from '@/features/planning/MealWarnings.vue'
import { describeMealLines } from './mealLines'
import type { NextDay } from './tonight'

defineProps<{ days: NextDay[]; phone: boolean; offline: boolean }>()
const emit = defineEmits<{ add: [day: string] }>()
</script>

<template>
  <div v-if="phone" class="flex min-h-22 items-center gap-2 border-t border-line py-3" data-next-day :data-date="days[0]!.day">
    <MealRow v-if="days[0]!.meal" :meal="days[0]!.meal" :more="days[0]!.more" label="Tomorrow" />
    <button v-else type="button" class="flex min-h-16 min-w-0 flex-1 cursor-pointer items-center gap-3.5 text-left disabled:cursor-default disabled:opacity-60" :disabled="offline" data-next-add @click="emit('add', days[0]!.day)">
      <span class="flex h-16 w-21 shrink-0 items-center justify-center rounded-[0.625rem] border-[1.5px] border-dashed border-edge"><AppIcon name="lucide:plus" class="size-5" aria-hidden="true" /></span>
      <span><span class="block text-sm text-ink-muted">Tomorrow</span><span class="block font-semibold">Add a dinner</span></span>
    </button>
    <RouterLink to="/plan" aria-label="Open the plan" class="flex size-11 shrink-0 items-center justify-center text-ink-muted">
      <AppIcon name="lucide:chevron-right" class="size-5" aria-hidden="true" />
    </RouterLink>
  </div>
  <section v-else aria-labelledby="tonight-next">
    <div class="mb-3 flex flex-wrap items-center justify-between gap-x-4">
      <h2 id="tonight-next" class="text-[1.625rem] leading-tight font-bold">The next five days</h2>
      <RouterLink to="/plan" class="inline-flex min-h-11 items-center text-[0.9375rem] font-semibold text-primary underline">Open the plan</RouterLink>
    </div>
    <ol class="grid grid-cols-5 gap-3 xl:gap-4.5">
      <li v-for="{ day, meal, more } in days" :key="day" class="min-w-0" data-next-day :data-date="day">
        <p class="mb-2 text-sm font-semibold text-ink-muted"><span class="sr-only">{{ formatDayInWords(day) }}</span><span aria-hidden="true">{{ formatShortDay(day) }}</span></p>
        <component
          :is="meal.recipeId && !meal.recipeGone ? RouterLink : 'div'"
          v-if="meal"
          :to="meal.recipeId && !meal.recipeGone ? `/recipes/${meal.recipeId}` : undefined"
          class="block no-underline"
        >
          <span class="block aspect-4/3 overflow-hidden rounded-xl">
            <MealPicture v-if="meal.recipeId" :recipe-id="meal.recipeId" :title="getMealName(meal)" :photo="meal.photo" />
            <span v-else class="flex size-full items-center justify-center bg-tint text-ink-muted"><AppIcon :name="getMealIcon(meal)" class="size-7" aria-hidden="true" /></span>
          </span>
          <span class="mt-2.5 line-clamp-3 text-[0.9375rem] leading-snug font-semibold break-words">{{ getMealName(meal) }}</span>
          <span v-for="line in describeMealLines(meal, more)" :key="line" class="block text-sm break-words text-ink-muted">{{ line }}</span>
          <MealWarnings :conflicts="meal.foodConflicts" />
        </component>
        <button
          v-else
          type="button"
          class="flex aspect-4/3 w-full cursor-pointer flex-col items-center justify-center gap-1.5 rounded-xl border-[1.5px] border-dashed border-edge text-sm font-semibold disabled:cursor-default disabled:opacity-60"
          :aria-label="`Add a dinner on ${formatDayInWords(day)}`"
          :disabled="offline"
          data-next-add
          @click="emit('add', day)"
        >
          <AppIcon name="lucide:plus" class="size-5" aria-hidden="true" />
          Add a dinner
        </button>
      </li>
    </ol>
  </section>
</template>
