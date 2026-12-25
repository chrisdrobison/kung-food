<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ApiProblem } from '@/api'
import PanelFoot from '@/features/account/PanelFoot.vue'
import HouseholdInvitations from '@/features/invitations/HouseholdInvitations.vue'
import type { InvitationBook } from '@/features/invitations/useInvitations'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChoiceButtons from '@/ui/AppChoiceButtons.vue'
import { useAppToast } from '@/ui/useAppToast'
import HouseholdMembers from './HouseholdMembers.vue'
import { getHouseholdNameRefusal, needsConnectionToChange } from './householdNames'
import { suspendedSentence } from './householdSuspended'
import NameField from './NameField.vue'
import type { HouseholdView } from './useAccountHousehold'

const props = defineProps<{ view: HouseholdView; invitations: InvitationBook; blocked: boolean }>()

const toast = useAppToast()
const announcement = ref('')

const isOwner = computed(() => props.view.household?.role === 'Owner')
const options = computed(() =>
  props.view.households.map((h) => ({ label: h.suspended ? `${h.name}: ${suspendedSentence}` : h.name, value: h.id, disabled: h.suspended })),
)

watch(
  () => props.view.household?.id,
  (next, previous) => {
    if (previous && next && next !== previous) announcement.value = `You are now in ${props.view.household!.name}.`
  },
)

/** Renames the household the field was drawn for, also after another one is chosen. */
function makeRename(householdId: string) {
  return async (name: string) => {
    try {
      await props.view.rename(householdId, name)
      announcement.value = `The household is now ${name}.`
      return null
    } catch (error) {
      const { message } = toFailure(error)
      if (error instanceof ApiProblem && error.status === 400) return message
      toast.fail(message, 'Could not rename the household')
      if (error instanceof ApiProblem && (error.status === 403 || error.status === 404)) await props.view.load()
      return false
    }
  }
}
</script>

<template>
  <div class="space-y-5" data-household>
    <p class="sr-only" role="status" aria-live="polite" data-household-announcement>{{ announcement }}</p>

    <div v-if="view.failure" class="space-y-3">
      <AppAlert tone="caution" data-household-load-failed>{{ view.failure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-household-retry @click="view.load()" />
    </div>
    <p v-else-if="!view.household" class="text-ink-muted">Loading…</p>
    <template v-else>
      <NameField
        v-if="isOwner"
        :key="view.household.id"
        label="Name"
        :value="view.household.name"
        :disabled="blocked"
        :input-attrs="{ 'data-household-name-input': '' }"
        :refuse="getHouseholdNameRefusal"
        :save="makeRename(view.household.id)"
      />
      <p v-else class="font-heading text-xl font-bold [overflow-wrap:anywhere]" data-household-name>{{ view.household.name }}</p>
      <p v-if="isOwner && blocked" class="text-ink-muted" data-household-offline>{{ needsConnectionToChange }}</p>

      <div v-if="options.length > 1">
        <h3 class="mb-1 text-[0.9375rem] font-bold">Switch household</h3>
        <AppChoiceButtons
          rows
          label="Switch household"
          :model-value="view.household.id"
          :options="options"
          data-household-choose
          @update:model-value="view.choose($event!)"
        />
      </div>

      <HouseholdMembers :view="view" :blocked="blocked" />
      <HouseholdInvitations v-if="isOwner" :key="view.household.id" :book="invitations" :members="view.household.members ?? []" :blocked="blocked" />
    </template>
    <PanelFoot />
  </div>
</template>
