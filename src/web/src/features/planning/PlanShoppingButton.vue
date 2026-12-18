<script setup lang="ts">
import { computed } from 'vue'
import type { WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import PlanShoppingDialog from './PlanShoppingDialog.vue'
import { offlineNoteId, shopNoteId, shopReason } from './plannedMeals'

const props = defineProps<{
  week: WeekPlanDetail
  today: string
  online: boolean
  /** The answer, or null when the change was not kept. */
  add: (mealIds: string[], leaveOutPantry: boolean) => Promise<WeekAddedToShoppingListDetail | null>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const reason = computed(() => (props.online ? shopReason(props.week) : null))
const describedBy = computed(() => (!props.online ? offlineNoteId : reason.value ? shopNoteId : undefined))
</script>

<template>
  <AppButton
    variant="secondary"
    label="Add to shopping"
    :disabled="!online || reason !== null"
    :aria-describedby="describedBy"
    data-plan-shop
    @click="open = true"
  />
  <PlanShoppingDialog v-if="open" v-model:open="open" :week="week" :today="today" :add="add" :problem="problem" />
</template>
