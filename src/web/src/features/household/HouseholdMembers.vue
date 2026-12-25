<script setup lang="ts">
import { computed, ref } from 'vue'
import { ApiProblem } from '@/api'
import type { HouseholdMember } from '@/api'
import { findPanelControl } from '@/features/account/findPanelControl'
import { toFailure } from '@/features/recipe/recipeSource'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import type { HouseholdView } from './useAccountHousehold'

const props = defineProps<{ view: HouseholdView; blocked: boolean }>()

const session = useSessionStore()
const problem = ref<string | null>(null)
useErrorToast(problem, 'Could not change who is an owner')
const working = ref(false)
const announcement = ref('')
const making = ref<HouseholdMember | null>(null)
const makingOpen = computed({ get: () => making.value !== null, set: (open) => (open ? undefined : (making.value = null)) })
const steppingDown = ref(false)

const members = computed(() => props.view.household?.members ?? [])
const myId = computed(() => session.account?.id)
const isOwner = computed(() => props.view.household?.role === 'Owner')
const owners = computed(() => members.value.filter((m) => m.role === 'Owner').length)

let changed: { button: string; accountId: string } | null = null

/** Where focus goes once a change is confirmed: the next such button, or else Done. */
function findFocusAfterChange() {
  if (!changed) return
  const { button, accountId } = changed
  changed = null
  return findPanelControl(`[data-household-member]:not([data-household-member="${accountId}"]) ${button}`)
}

async function change(work: (householdId: string) => Promise<void>, done: string) {
  const householdId = props.view.household?.id
  if (working.value || props.blocked || !householdId) return
  working.value = true
  problem.value = null
  try {
    await work(householdId)
    announcement.value = done
  } catch (error) {
    problem.value = toFailure(error).message
    if (error instanceof ApiProblem && [403, 404, 409].includes(error.status)) await props.view.load()
  } finally {
    working.value = false
  }
}

function makeOwner() {
  const member = making.value
  if (!member) return
  changed = { button: '[data-household-make-owner]', accountId: member.accountId }
  void change((householdId) => props.view.makeOwner(householdId, member.accountId), `${member.displayName} is now an owner.`)
  making.value = null
}

function stepDown() {
  changed = { button: '[data-household-step-down]', accountId: myId.value ?? '' }
  void change((householdId) => props.view.stepDown(householdId), 'You are now a member.')
  steppingDown.value = false
}
</script>

<template>
  <div v-if="members.length" data-household-members>
    <p class="sr-only" role="status" aria-live="polite" data-household-members-announcement>{{ announcement }}</p>
    <h3 class="mb-1 text-[0.9375rem] font-bold">Members</h3>
    <ul class="divide-y divide-line border-t border-line">
      <li v-for="member in members" :key="member.accountId" class="flex min-h-[3.0625rem] flex-wrap items-center gap-x-3 gap-y-1 py-1.5" :data-household-member="member.accountId">
        <span class="min-w-0 flex-1 [overflow-wrap:anywhere]">
          <span class="block font-semibold">{{ member.displayName }}<span v-if="member.accountId === myId"> (you)</span></span>
          <span class="block text-sm text-ink-muted" data-household-member-role>{{ member.role === 'Owner' ? 'Owner' : 'Member' }}</span>
        </span>
        <AppButton
          v-if="isOwner && member.accountId !== myId && member.role === 'Member'"
          variant="secondary"
          small
          label="Make owner"
          :disabled="blocked"
          data-household-make-owner
          @click="making = member"
        />
        <AppButton
          v-else-if="isOwner && member.accountId === myId && owners > 1"
          variant="secondary"
          small
          label="Step down"
          :disabled="blocked"
          data-household-step-down
          @click="steppingDown = true"
        />
      </li>
    </ul>

    <AppDialog v-model:open="makingOpen" :title="`Make ${making?.displayName ?? ''} an owner?`" :focus-after-close="findFocusAfterChange">
      <p>Owners can rename the household and invite people.</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-household-make-owner-cancel @click="making = null" />
        <AppButton label="Make owner" :disabled="blocked" :loading="working" data-household-make-owner-yes @click="makeOwner" />
      </template>
    </AppDialog>

    <AppDialog v-model:open="steppingDown" title="Step down as owner?" :focus-after-close="findFocusAfterChange">
      <p>You stay a member. Only an owner can make you an owner again.</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-household-step-down-cancel @click="steppingDown = false" />
        <AppButton label="Step down" :disabled="blocked" :loading="working" data-household-step-down-yes @click="stepDown" />
      </template>
    </AppDialog>
  </div>
</template>
