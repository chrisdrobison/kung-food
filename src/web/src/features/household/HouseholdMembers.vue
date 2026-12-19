<script setup lang="ts">
import { computed, ref } from 'vue'
import { ApiProblem } from '@/api'
import type { HouseholdMember } from '@/api'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import HouseholdInvitations from '@/features/invitations/HouseholdInvitations.vue'
import { makeCurrentHouseholdOwner, stepDownInCurrentHousehold } from './householdSource'
import type { HouseholdView } from './useHousehold'

const props = defineProps<{ view: HouseholdView; offline?: boolean }>()

const online = useOnline()
const session = useSessionStore()
const problem = ref<string | null>(null)
const working = ref(false)
const announcement = ref('')
const making = ref<HouseholdMember | null>(null)
const makingOpen = computed({ get: () => making.value !== null, set: (open) => (open ? undefined : (making.value = null)) })
const steppingDown = ref(false)

const members = computed(() => props.view.household?.members ?? [])
const myId = computed(() => session.account?.id)
const isOwner = computed(() => props.view.household?.role === 'Owner')
const owners = computed(() => members.value.filter((m) => m.role === 'Owner').length)
const blocked = computed(() => !!props.offline || !online.value)

async function change(work: () => Promise<Parameters<HouseholdView['put']>[0]>, done: string) {
  if (working.value || blocked.value) return
  working.value = true
  problem.value = null
  try {
    props.view.put(await work())
    announcement.value = done
  } catch (error) {
    problem.value = failureOf(error).message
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
    <h3 class="mt-4 text-sm font-medium text-ink-muted">Members</h3>
    <AccountRows>
      <AccountRow v-for="member in members" :key="member.accountId" :data-household-member="member.accountId">
        <template #name>{{ member.displayName }}<span v-if="member.accountId === myId"> (you)</span></template>
        <span data-household-member-role>{{ member.role === 'Owner' ? 'Owner' : 'Member' }}</span>
        <template v-if="isOwner && member.accountId !== myId && member.role === 'Member'" #action>
          <AppButton variant="secondary" small label="Make owner" :disabled="blocked" data-household-make-owner @click="making = member" />
        </template>
        <template v-else-if="isOwner && member.accountId === myId && owners > 1" #action>
          <AppButton variant="secondary" small label="Step down" :disabled="blocked" data-household-step-down @click="steppingDown = true" />
        </template>
      </AccountRow>
    </AccountRows>

    <HouseholdInvitations v-if="isOwner" :members="members" :blocked="blocked" />

    <AppAlert v-if="problem" tone="caution" title="Could not change who is an owner" class="mt-3" data-household-members-problem>{{ problem }}</AppAlert>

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
