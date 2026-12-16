<script setup lang="ts">
import { computed } from 'vue'
import type { ProposalLockRequest, ProposalNightRequest, ProposalPreferenceRequest, ProposalPantryFirst, ProposalPickRequest, WeekPlanDetail, WeekProposalDetail, WeekWishesDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import PlanSuggestDialog from './PlanSuggestDialog.vue'
import { offlineNoteId, suggestNoteId, suggestReason } from './plannedMeals'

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

const reason = computed(() => (props.online ? suggestReason(props.week, props.today) : null))
const describedBy = computed(() => (!props.online ? offlineNoteId : reason.value ? suggestNoteId : undefined))
</script>

<template>
  <AppButton
    variant="primary"
    label="Suggest meals"
    :disabled="!online || reason !== null"
    :aria-describedby="describedBy"
    data-plan-suggest
    @click="open = true"
  />
  <PlanSuggestDialog v-if="open" v-model:open="open" :week="week" :today="today" :propose="propose" :read-wishes="readWishes" :accept="accept" :problem="problem" />
</template>
