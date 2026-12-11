<script setup lang="ts">
import { computed } from 'vue'
import type { WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import PlanShoppingDialog from './PlanShoppingDialog.vue'

const props = defineProps<{
  week: WeekPlanDetail
  today: string
  online: boolean
  /** The answer, or null when the change was not kept. */
  add: (mealIds: string[]) => Promise<WeekAddedToShoppingListDetail | null>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const reason = computed(() => {
  if (!props.online) return 'Adding the week to the shopping list needs a connection.'
  if (!props.week.meals.some((meal) => meal.kind === 'Recipe' && !meal.recipeGone)) return 'This week has no recipe to add. Eating out does not go on the list.'
  return null
})
const noteId = 'plan-shop-note'
</script>

<template>
  <div class="flex flex-col items-start gap-1">
    <AppButton
      variant="secondary"
      label="Add to shopping list"
      :disabled="reason !== null"
      :aria-describedby="reason ? noteId : undefined"
      data-plan-shop
      @click="open = true"
    />
    <p v-if="reason" :id="noteId" class="text-sm text-ink-muted" data-plan-shop-reason>{{ reason }}</p>
    <PlanShoppingDialog v-if="open" v-model:open="open" :week="week" :today="today" :add="add" :problem="problem" />
  </div>
</template>
