<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ApiProblem } from '@/api'
import { toFailure, useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import AdminSignInAgain from './AdminSignInAgain.vue'
import { changeAdmin } from './adminRoleSource'
import { formatConfirmBody, formatConfirmLabel, formatConfirmTitle, signInAgainType, type AdminRoleMode } from './adminRoleText'

const props = defineProps<{ mode: AdminRoleMode; accountId: string; email: string }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ changed: [] }>()

const router = useRouter()
const session = useSessionStore()

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

const own = computed(() => session.account?.id === props.accountId)

watch(open, (now) => {
  if (!now) return
  step.value = 'confirm'
  failure.value = null
})

async function attempt() {
  try {
    await changeAdmin(props.mode, props.accountId)
  } catch (error) {
    if (error instanceof ApiProblem && error.type === signInAgainType) return 'sign-in-again' as const
    failure.value = toFailure(error).message
    return 'failed' as const
  }
  open.value = false
  emit('changed')
  if (props.mode === 'revoke' && own.value) {
    await session.load()
    void router.push('/')
  }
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
      <AppButton label="Cancel" variant="secondary" @click="open = false" />
      <AppButton :label="formatConfirmLabel(mode)" :loading="working" :variant="mode === 'revoke' ? 'danger' : 'primary'" @click="confirm" />
    </template>
  </AppDialog>
  <AdminSignInAgain v-else v-model:open="open" v-model:failure="failure" :attempt="attempt" />
</template>
