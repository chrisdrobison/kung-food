<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { ApiProblem } from '@/api'
import AdminSignInAgain from '@/features/admin/AdminSignInAgain.vue'
import { formatNamedFailure } from '@/features/admin/adminChangeText'
import { signInAgainType } from '@/features/admin/adminRoleText'
import { forgetLastSignIn } from '@/features/session/lastSignIn'
import { toFailure, useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { deleteAccount, loadAccountDeletionPreview } from './accountDeletionSource'
import { describeAlsoDeletedHouseholds, deleteAccountLabel, formatDeletionDialogTitle, formatEmailFieldLabel, emailMatches, describeWhatIsDeleted, keptText } from './accountDeletionText'

/** Without an account id it is the signed-in person's own account; with one, an admin deleting that account. */
const props = defineProps<{ email: string; accountId?: string; afterChange?: () => Promise<unknown> | void }>()
const open = defineModel<boolean>('open', { default: false })
// Fixed as the dialog opens, so nothing it sends can move to another account.
const { email, accountId, afterChange } = props
const toast = useAppToast()
let left = false
onBeforeUnmount(() => (left = true))

const session = useSessionStore()

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const typed = ref('')
const households = ref<string[] | null>(null)
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

const own = computed(() => !accountId)
const named = computed(() => (own.value ? null : email))
const endsSession = computed(() => own.value || accountId === session.account?.id)
const matches = computed(() => households.value !== null && emailMatches(typed.value, email))
const also = computed(() => describeAlsoDeletedHouseholds(own.value, households.value ?? []))

onMounted(async () => {
  try {
    households.value = await loadAccountDeletionPreview(accountId ?? null)
  } catch (error) {
    failure.value = toFailure(error).message
  }
})

async function attempt() {
  try {
    await deleteAccount(accountId ?? null, typed.value.trim())
  } catch (error) {
    if (error instanceof ApiProblem && error.type === signInAgainType) return 'sign-in-again' as const
    const message = toFailure(error).message
    if (left) toast.fail(formatNamedFailure(email, message))
    else failure.value = message
    return 'failed' as const
  }
  if (!left) open.value = false
  if (endsSession.value) {
    forgetLastSignIn()
    await session.signOut()
  } else await afterChange?.()
  return 'done' as const
}

async function confirm() {
  if (working.value || !matches.value) return
  working.value = true
  failure.value = null
  const outcome = await attempt()
  working.value = false
  if (outcome === 'sign-in-again') step.value = 'sign-in-again'
}
</script>

<template>
  <AppDialog v-if="step === 'confirm'" v-model:open="open" :title="formatDeletionDialogTitle(named)">
    <p>{{ describeWhatIsDeleted(own) }}</p>
    <p v-if="also" class="mt-2" data-also-deleted>{{ also }}</p>
    <p v-if="own" class="mt-2">{{ keptText }}</p>
    <AppField v-model="typed" class="mt-3" :label="formatEmailFieldLabel(named)" name="confirm-email" autocomplete="off" />
    <template #actions>
      <AppButton label="Cancel" variant="secondary" :disabled="working" @click="open = false" />
      <AppButton :label="deleteAccountLabel" variant="danger" :disabled="!matches" :loading="working" @click="confirm" />
    </template>
  </AppDialog>
  <AdminSignInAgain v-else v-model:open="open" v-model:failure="failure" :attempt="attempt" />
</template>
