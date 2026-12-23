<script setup lang="ts">
import { computed } from 'vue'
import type { WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import PlanShoppingDialog from './PlanShoppingDialog.vue'
import { offlineNoteId, shopNoteId, getShopDisabledReason } from './plannedMeals'

const props = defineProps<{
  week: WeekPlanDetail
  today: string
  online: boolean
  /** The answer, or null when the change was not kept. */
  add: (mealIds: string[], leaveOutPantry: boolean) => Promise<WeekAddedToShoppingListDetail | null>
  /** Draws only the dialog, for a page that has the action in a menu. */
  dialogOnly?: boolean
}>()
const open = defineModel<boolean>('open', { default: false })

const reason = computed(() => (props.online ? getShopDisabledReason(props.week) : null))
const describedBy = computed(() => (!props.online ? offlineNoteId : reason.value ? shopNoteId : undefined))
</script>

<template>
  <AppButton
    v-if="!dialogOnly"
    variant="secondary"
    label="Add to shopping"
    :disabled="!online || reason !== null"
    :aria-describedby="describedBy"
    data-plan-shop
    @click="open = true"
  />
  <PlanShoppingDialog v-if="open" v-model:open="open" :week="week" :today="today" :add="add" />
</template>
