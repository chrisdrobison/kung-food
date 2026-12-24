<script setup lang="ts">
import { computed, ref } from 'vue'
import { ApiProblem } from '@/api'
import type { HouseholdMember } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { makeCurrentHouseholdOwner, stepDownInCurrentHousehold } from './householdSource'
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

async function change(work: () => Promise<Parameters<HouseholdView['put']>[0]>, done: string) {
  if (working.value || props.blocked) return
  working.value = true
  problem.value = null
  try {
    props.view.put(await work())
    announcement.value = done
  } catch (error) {
    problem.value = toFailure(error).message
    if (error instanceof ApiProblem && [403, 404, 409].includes(error.status)) await props.view.load()
  } finally {
    working.value = false
    making.value = null
    steppingDown.value = false
  }
}

const makeOwner = () => {
  const member = making.value
  if (member) void change(() => makeCurrentHouseholdOwner(member.accountId), `${member.displayName} is now an owner.`)
}
const stepDown = () => void change(stepDownInCurrentHousehold, 'You are now a member.')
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

    <AppDialog v-model:open="makingOpen" :title="`Make ${making?.displayName ?? ''} an owner?`">
      <p>Owners can rename the household and invite people.</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-household-make-owner-cancel @click="making = null" />
        <AppButton label="Make owner" :loading="working" data-household-make-owner-yes @click="makeOwner" />
      </template>
    </AppDialog>

    <AppDialog v-model:open="steppingDown" title="Step down as owner?">
      <p>You stay a member. Only an owner can make you an owner again.</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-household-step-down-cancel @click="steppingDown = false" />
        <AppButton label="Step down" :loading="working" data-household-step-down-yes @click="stepDown" />
      </template>
    </AppDialog>
  </div>
</template>
