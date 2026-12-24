<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ApiProblem } from '@/api'
import AdminSignInAgain from '@/features/admin/AdminSignInAgain.vue'
import { signInAgainType } from '@/features/admin/adminRoleText'
import { forgetLastSignIn } from '@/features/session/lastSignIn'
import { toFailure, useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { deleteAccount, loadAccountDeletionPreview } from './accountDeletionSource'
import { describeAlsoDeletedHouseholds, deleteAccountLabel, formatDeletionDialogTitle, formatEmailFieldLabel, emailMatches, describeWhatIsDeleted, keptText } from './accountDeletionText'

/** Without an account id it is the signed-in person's own account; with one, an admin deleting that account. */
const props = defineProps<{ email: string; accountId?: string }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ changed: [] }>()

const session = useSessionStore()

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const typed = ref('')
const households = ref<string[] | null>(null)
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

const own = computed(() => !props.accountId)
const named = computed(() => (own.value ? null : props.email))
const endsSession = computed(() => own.value || props.accountId === session.account?.id)
const matches = computed(() => households.value !== null && emailMatches(typed.value, props.email))
const also = computed(() => describeAlsoDeletedHouseholds(own.value, households.value ?? []))

watch(
  open,
  async (now) => {
    if (!now) return
    step.value = 'confirm'
    typed.value = ''
    households.value = null
    failure.value = null
    try {
      households.value = await loadAccountDeletionPreview(props.accountId ?? null)
    } catch (error) {
      failure.value = toFailure(error).message
    }
  },
  { immediate: true },
)

async function attempt() {
  try {
    await deleteAccount(props.accountId ?? null, typed.value.trim())
  } catch (error) {
    if (error instanceof ApiProblem && error.type === signInAgainType) return 'sign-in-again' as const
    failure.value = toFailure(error).message
    return 'failed' as const
  }
  open.value = false
  if (endsSession.value) {
    forgetLastSignIn()
    await session.signOut()
  } else emit('changed')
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
      <AppButton label="Cancel" variant="secondary" @click="open = false" />
      <AppButton :label="deleteAccountLabel" variant="danger" :disabled="!matches" :loading="working" @click="confirm" />
    </template>
  </AppDialog>
  <AdminSignInAgain v-else v-model:open="open" v-model:failure="failure" :attempt="attempt" />
</template>
