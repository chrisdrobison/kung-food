<script setup lang="ts">
import { computed } from 'vue'
import type { ProposalLockRequest, ProposalNightRequest, ProposalPreferenceRequest, ProposalPantryFirst, ProposalPickRequest, WeekPlanDetail, WeekProposalDetail, WeekWishesDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import PlanSuggestDialog from './PlanSuggestDialog.vue'
import { weekDays } from './weekDates'

const props = defineProps<{
  week: WeekPlanDetail
  today: string
  online: boolean
  propose: (days: string[], without: string[], nights: ProposalNightRequest[], locked: ProposalLockRequest[], leftoversNights: number, preferences: ProposalPreferenceRequest[], pantryFirst: ProposalPantryFirst) => Promise<WeekProposalDetail>
  readWishes?: (days: string[], text: string) => Promise<WeekWishesDetail>
  /** Whether the meals were added. */
  accept: (picks: ProposalPickRequest[]) => Promise<boolean>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const reason = computed(() => {
  if (!props.online) return 'Suggesting meals needs a connection.'
  if (!weekDays(props.week.week).some((day) => day >= props.today)) return 'This week is over.'
  return null
})
const noteId = 'plan-suggest-note'
</script>

<template>
  <div class="flex flex-col items-start gap-1">
    <AppButton
      variant="secondary"
      label="Suggest meals"
      :disabled="reason !== null"
      :aria-describedby="reason ? noteId : undefined"
      data-plan-suggest
      @click="open = true"
    />
    <p v-if="reason" :id="noteId" class="text-sm text-ink-muted" data-plan-suggest-reason>{{ reason }}</p>
    <PlanSuggestDialog v-if="open" v-model:open="open" :week="week" :today="today" :propose="propose" :read-wishes="readWishes" :accept="accept" :problem="problem" />
  </div>
</template>
