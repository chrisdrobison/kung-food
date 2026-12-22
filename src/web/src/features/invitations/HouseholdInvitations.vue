<script setup lang="ts">
import { nextTick, onMounted, ref } from 'vue'
import type { HouseholdMember } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { formatInvitationLine, onceLine } from './invitationText'
import { useInvitations } from './useInvitations'

const props = defineProps<{ members: HouseholdMember[]; blocked: boolean }>()

const root = ref<HTMLElement | null>(null)
const { invitations, link, working, loadFailure, problem, announcement, load, make, withdraw, copy } = useInvitations()
useErrorToast(problem)

const findMakerName = (id: string) => props.members.find((m) => m.accountId === id)?.displayName ?? null

onMounted(() => {
  if (!props.blocked) void load()
})

async function makeAndShow() {
  await make()
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-invitation-link]')?.focus()
}

const copyLink = () => copy(root.value?.querySelector<HTMLInputElement>('[data-invitation-link]') ?? null)
</script>

<template>
  <div ref="root" class="mt-4 space-y-3" data-invitations>
    <p class="sr-only" role="status" aria-live="polite" data-invitations-announcement>{{ announcement }}</p>
    <AppAlert v-if="loadFailure" tone="caution" data-invitations-load-failed>{{ loadFailure }}</AppAlert>

    <AppButton variant="secondary" label="Invite someone" :disabled="blocked" :loading="working" data-invitation-make @click="makeAndShow" />

    <div v-if="link" class="space-y-3" data-invitation-made>
      <AppField label="Link" :model-value="link" readonly autocomplete="off" :input-attrs="{ 'data-invitation-link': '' }" />
      <AppButton variant="secondary" label="Copy link" data-invitation-copy @click="copyLink" />
      <p class="text-ink-muted">{{ onceLine }}</p>
    </div>

    <ul v-if="invitations.length" class="divide-y divide-line">
      <li v-for="invitation in invitations" :key="invitation.id" class="flex items-center justify-between gap-3 py-2" data-invitation>
        <span class="min-w-0 break-words text-sm">{{ formatInvitationLine(findMakerName(invitation.createdBy), invitation.expiresAt) }}</span>
        <AppButton
          variant="quiet"
          class="shrink-0"
          label="Withdraw"
          aria-label="Withdraw this link"
          :disabled="blocked || working"
          @click="withdraw(invitation)"
        />
      </li>
    </ul>
  </div>
</template>
