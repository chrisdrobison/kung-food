<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ApiProblem } from '@/api'
import { failureOf, useSessionStore } from '@/features/session/useSessionStore'
import { useSignInMethodsStore } from '@/features/session/useSignInMethodsStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { changeAdmin } from './adminRoleSource'
import { confirmBody, confirmLabel, confirmTitle, signInAgainType, type AdminRoleMode } from './adminRoleText'

const props = defineProps<{ mode: AdminRoleMode; accountId: string; email: string }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ changed: [] }>()

const router = useRouter()
const session = useSessionStore()
const methods = useSignInMethodsStore()

const step = ref<'confirm' | 'sign-in-again'>('confirm')
const working = ref(false)
const failure = ref<string | null>(null)
const password = ref('')

const own = computed(() => session.account?.id === props.accountId)
const passkeys = computed(() => Number(methods.methods?.passkeys ?? 0) > 0)
const googleReturn = computed(() => `/api/auth/google/sign-in?reauthenticate=true&returnUrl=${encodeURIComponent(router.currentRoute.value.fullPath)}`)

watch(open, (now) => {
  if (!now) return
  step.value = 'confirm'
  failure.value = null
  password.value = ''
})

async function attempt() {
  try {
    await changeAdmin(props.mode, props.accountId)
  } catch (error) {
    if (error instanceof ApiProblem && error.type === signInAgainType) return 'sign-in-again' as const
    failure.value = failureOf(error).message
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
  if (outcome !== 'sign-in-again') return
  step.value = 'sign-in-again'
  await methods.load()
}

// A new sign-in is a new session. Another account, or one that cannot carry on, ends up at the start.
async function signedInAgain(result: Awaited<ReturnType<typeof session.signIn>>, before: string | undefined) {
  if (result) {
    failure.value = result.message
    return
  }
  if (session.account?.id !== before) {
    open.value = false
    void router.push('/')
    return
  }
  working.value = true
  failure.value = null
  const outcome = await attempt()
  working.value = false
  if (outcome === 'sign-in-again') failure.value = 'Could not confirm your sign-in. Try again.'
}

async function usePasskey() {
  if (working.value) return
  const before = session.account?.id
  working.value = true
  failure.value = null
  const result = await session.signIn()
  working.value = false
  await signedInAgain(result, before)
}

async function usePassword() {
  if (working.value) return
  const before = session.account?.id
  working.value = true
  failure.value = null
  const result = await session.signInWithPassword(session.account?.email ?? '', password.value)
  working.value = false
  await signedInAgain(result, before)
}
</script>

<template>
  <AppDialog v-if="step === 'confirm'" v-model:open="open" :title="confirmTitle(mode, email)">
    <p v-if="confirmBody(mode, own)">{{ confirmBody(mode, own) }}</p>
    <AppAlert v-if="failure" class="mt-3">{{ failure }}</AppAlert>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" @click="open = false" />
      <AppButton :label="confirmLabel(mode)" :loading="working" :variant="mode === 'revoke' ? 'danger' : 'primary'" @click="confirm" />
    </template>
  </AppDialog>
  <AppDialog v-else v-model:open="open" title="Sign in again" description="For your safety, sign in again to continue.">
    <div class="grid gap-3">
      <AppAlert v-if="failure">{{ failure }}</AppAlert>
      <AppButton v-if="passkeys" label="Use a passkey" icon="lucide:key-round" :loading="working" @click="usePasskey" />
      <form v-if="methods.hasPassword" class="grid gap-3" @submit.prevent="usePassword">
        <AppField :model-value="session.account?.email ?? ''" label="Email" type="email" name="email" readonly />
        <AppField v-model="password" label="Password" type="password" name="password" autocomplete="current-password" />
        <AppButton type="submit" label="Use your password" variant="secondary" :loading="working" />
      </form>
      <AppButton v-if="methods.googleLinked" label="Continue with Google" variant="secondary" external :to="googleReturn" />
    </div>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" @click="open = false" />
    </template>
  </AppDialog>
</template>
