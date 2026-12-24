<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import type { HouseholdMember } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { formatInvitationLine, onceLine } from './invitationText'
import type { InvitationBook } from './useInvitations'

const props = defineProps<{ book: InvitationBook; members: HouseholdMember[]; blocked: boolean }>()

const root = ref<HTMLElement | null>(null)

const findMakerName = (id: string) => props.members.find((m) => m.accountId === id)?.displayName ?? null

watch(
  () => props.blocked,
  (blocked) => !blocked && void props.book.load(),
  { immediate: true },
)

async function makeAndShow() {
  await props.book.make()
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-invitation-link]')?.focus()
}

const copyLink = () => props.book.copy(root.value?.querySelector<HTMLInputElement>('[data-invitation-link]') ?? null)
</script>

<template>
  <div ref="root" class="space-y-3" data-invitations>
    <p class="sr-only" role="status" aria-live="polite" data-invitations-announcement>{{ book.announcement }}</p>
    <AppAlert v-if="book.loadFailure" tone="caution" data-invitations-load-failed>{{ book.loadFailure }}</AppAlert>

    <AppButton variant="secondary" label="Invite someone" :disabled="blocked" :loading="book.working" data-invitation-make @click="makeAndShow" />

    <div v-if="book.link" class="space-y-3" data-invitation-made>
      <AppField label="Link" :model-value="book.link" readonly autocomplete="off" :input-attrs="{ 'data-invitation-link': '' }" />
      <AppButton variant="secondary" label="Copy link" data-invitation-copy @click="copyLink" />
      <p class="text-ink-muted">{{ onceLine }}</p>
    </div>

    <ul v-if="book.invitations.length" class="divide-y divide-line">
      <li v-for="invitation in book.invitations" :key="invitation.id" class="flex items-center justify-between gap-3 py-2" data-invitation>
        <span class="min-w-0 break-words text-sm">{{ formatInvitationLine(findMakerName(invitation.createdBy), invitation.expiresAt) }}</span>
        <AppButton
          variant="quiet"
          class="shrink-0"
          label="Withdraw"
          aria-label="Withdraw this link"
          :disabled="blocked || book.working"
          @click="book.withdraw(invitation)"
        />
      </li>
    </ul>
  </div>
</template>
