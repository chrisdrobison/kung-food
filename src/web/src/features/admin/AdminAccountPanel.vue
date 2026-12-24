<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import type { AdminAccount } from '@/api'
import DeleteAccountDialog from '@/features/account/DeleteAccountDialog.vue'
import { toFailure, useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useAppToast } from '@/ui/useAppToast'
import AdminPanelAction from './AdminPanelAction.vue'
import AdminRoleDialog from './AdminRoleDialog.vue'
import { notReadAgainText } from './adminChangeText'
import {
  formatDisabledToast,
  formatEnabledToast,
  formatJoinedDate,
  formatMembership,
  formatSignInMethods,
} from './adminAccountsText'
import { formatLastSignInInPanel } from './adminDateText'
import { disable, enable } from './adminDisableSource'
import { useChangeFailure } from './useChangeFailure'
import { useUndoOffer } from './useUndoOffer'

const props = defineProps<{
  account: AdminAccount
  /** Reads the list again; answers whether it was read. */
  reload: () => Promise<boolean>
  focusAfterClose: () => Pick<HTMLElement, 'focus'> | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const session = useSessionStore()
const toast = useAppToast()
const { offerUndoFor, takeUndoFor } = useUndoOffer()
/** The accounts with a change still running. */
const busy = reactive(new Set<string>())
const { failure, reportFailure } = useChangeFailure((id) => open.value && props.account.id === id)
const changingRole = ref(false)
/** Fixed as the dialog opens, so the answer does not change its words before it has closed. */
const roleMode = ref<'grant' | 'revoke'>('grant')
const deleting = ref(false)
const own = computed(() => session.account?.id === props.account.id)

function closeDialogs() {
  changingRole.value = false
  deleting.value = false
}

watch(
  () => props.account.id,
  () => {
    failure.value = null
    closeDialogs()
  },
)
watch(open, (now) => now || closeDialogs())

function askAboutRole() {
  roleMode.value = props.account.isInstanceAdmin ? 'revoke' : 'grant'
  changingRole.value = true
}

/** Disables or enables; answers with the sentence of a refusal. */
async function changeSignIn(accountId: string, change: typeof disable | typeof enable) {
  try {
    await change(accountId)
  } catch (error) {
    return toFailure(error).message
  }
  if (!(await props.reload())) toast.fail(notReadAgainText)
  return null
}

/** Takes a deleted account's Undo away and reads the list again. */
const buildDeletionCleaner = (accountId: string) => async () => {
  takeUndoFor(accountId)
  await props.reload()
}

async function toggleSignIn() {
  const { id, displayName, isDisabled } = props.account
  if (busy.has(id)) return
  busy.add(id)
  failure.value = null
  if (isDisabled) takeUndoFor(id)
  const problem = await changeSignIn(id, isDisabled ? enable : disable)
  busy.delete(id)
  if (problem) reportFailure({ id, name: displayName }, problem)
  else if (isDisabled) toast.say(formatEnabledToast(displayName))
  else offerUndoFor(id, formatDisabledToast(displayName), () => changeSignIn(id, enable))
}
</script>

<template>
  <AppSidePanel v-model:open="open" :title="account.displayName" :description="account.email" beside :focus-after-close="focusAfterClose">
    <div :key="account.id" data-account-panel>
      <dl class="divide-y divide-line border-t border-line text-[0.9375rem]">
        <div class="flex items-baseline justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">Household</dt>
          <dd class="min-w-0 text-right font-semibold [overflow-wrap:anywhere]">
            <span v-for="household in account.households" :key="household.id" class="block">
              <RouterLink class="inline-flex min-h-(--kf-hit) items-center text-primary underline" :to="{ path: '/admin/households', query: { open: household.id } }">
                {{ formatMembership(household) }}
              </RouterLink>
            </span>
            <span v-if="!account.households.length">None</span>
          </dd>
        </div>
        <div class="flex justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">Signs in with</dt>
          <dd class="text-right font-semibold">{{ formatSignInMethods(account.signInMethods) }}</dd>
        </div>
        <div class="flex justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">Last sign-in</dt>
          <dd class="text-right font-semibold">{{ formatLastSignInInPanel(account.lastSignInAt) }}</dd>
        </div>
        <div class="flex justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">Joined</dt>
          <dd class="text-right font-semibold">{{ formatJoinedDate(account.createdAt) }}</dd>
        </div>
      </dl>
      <div class="pt-3">
        <AdminPanelAction title="Admin" text="Can manage every account and household.">
          <AppButton variant="secondary" :label="account.isInstanceAdmin ? 'Remove admin' : 'Make admin'" data-role @click="askAboutRole" />
        </AdminPanelAction>
        <AdminPanelAction
          v-if="account.isDisabled || !own"
          :title="account.isDisabled ? 'Enable' : 'Disable'"
          :text="account.isDisabled ? `Can't sign in now.` : `Can't sign in until you enable the account.`"
        >
          <!-- One button for both, so focus stays on what took the other's place. -->
          <AppButton
            variant="secondary"
            :class="account.isDisabled ? '' : 'text-tone-bad-ink'"
            :label="account.isDisabled ? 'Enable' : 'Disable'"
            data-sign-in-change
            @click="toggleSignIn"
          />
        </AdminPanelAction>
        <AdminPanelAction title="Delete for good" text="Removes the account and how it signs in.">
          <AppButton variant="secondary" class="text-tone-bad-ink" label="Delete" aria-label="Delete for good" @click="deleting = true" />
        </AdminPanelAction>
      </div>
    </div>
    <AdminRoleDialog v-if="changingRole" v-model:open="changingRole" :mode="roleMode" :account-id="account.id" :email="account.email" :after-change="reload" />
    <DeleteAccountDialog v-if="deleting" v-model:open="deleting" :account-id="account.id" :email="account.email" :after-change="buildDeletionCleaner(account.id)" />

    <template #foot>
      <AppButton class="flex-1" label="Done" @click="open = false" />
    </template>
  </AppSidePanel>
</template>
