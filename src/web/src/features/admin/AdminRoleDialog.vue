<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ApiProblem } from '@/api'
import { toFailure, useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import AdminSignInAgain from './AdminSignInAgain.vue'
import { formatNamedFailure } from './adminChangeText'
import { changeAdmin } from './adminRoleSource'
import { formatConfirmBody, formatConfirmLabel, formatConfirmTitle, signInAgainType, type AdminRoleMode } from './adminRoleText'

const props = defineProps<{ mode: AdminRoleMode; accountId: string; email: string; afterChange: () => Promise<unknown> | void }>()
const open = defineModel<boolean>('open', { default: false })
// Fixed as the dialog opens, so nothing it sends can move to another account.
const { mode, accountId, email, afterChange } = props
const toast = useAppToast()
let left = false
onBeforeUnmount(() => (left = true))

const router = useRouter()
const session = useSessionStore()

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

const own = computed(() => session.account?.id === accountId)

async function attempt() {
  try {
    await changeAdmin(mode, accountId)
  } catch (error) {
    if (error instanceof ApiProblem && error.type === signInAgainType) return 'sign-in-again' as const
    const message = toFailure(error).message
    if (left) toast.fail(formatNamedFailure(email, message))
    else failure.value = message
    return 'failed' as const
  }
  if (!left) open.value = false
  if (mode === 'revoke' && own.value) {
    await session.load()
    void router.push('/')
  } else await afterChange()
  return 'done' as const
}

async function confirm() {
  if (working.value) return
  working.value = true
  failure.value = null
  const outcome = await attempt()
  working.value = false
  if (outcome === 'sign-in-again') step.value = 'sign-in-again'
}
</script>

<template>
  <AppDialog v-if="step === 'confirm'" v-model:open="open" :title="formatConfirmTitle(mode, email)">
    <p v-if="formatConfirmBody(mode, own)">{{ formatConfirmBody(mode, own) }}</p>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" :disabled="working" @click="open = false" />
      <AppButton :label="formatConfirmLabel(mode)" :loading="working" :variant="mode === 'revoke' ? 'danger' : 'primary'" @click="confirm" />
    </template>
  </AppDialog>
  <AdminSignInAgain v-else v-model:open="open" v-model:failure="failure" :attempt="attempt" />
</template>
