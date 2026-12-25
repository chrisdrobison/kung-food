<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { useSessionStore } from '@/features/session/useSessionStore'
import { useSignInMethodsStore } from '@/features/session/useSignInMethodsStore'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'

/** What the dialog's action did when tried again after signing in. */
export type Attempt = () => Promise<'done' | 'sign-in-again' | 'failed'>

const props = defineProps<{ attempt: Attempt }>()
const open = defineModel<boolean>('open', { default: false })
const failure = defineModel<string | null>('failure', { default: null })

const router = useRouter()
const session = useSessionStore()
const methods = useSignInMethodsStore()

const working = ref(false)
const retrying = ref(false)
const password = ref('')

const passkeys = computed(() => Number(methods.methods?.passkeys ?? 0) > 0)
const googleReturn = computed(() => `/api/auth/google/sign-in?reauthenticate=true&returnUrl=${encodeURIComponent(router.currentRoute.value.fullPath)}`)

onMounted(() => void methods.load())
let left = false
onBeforeUnmount(() => (left = true))

/** Retries the action after a new sign-in, unless the dialog was closed meanwhile; another or unusable account goes to the start. */
async function handleSignedInAgain(result: Awaited<ReturnType<typeof session.signIn>>, before: string | undefined) {
  if (result) {
    failure.value = result.message
    return
  }
  if (session.account?.id !== before) {
    open.value = false
    void router.push('/')
    return
  }
  if (left || !open.value) return
  working.value = true
  failure.value = null
  retrying.value = true
  const outcome = await props.attempt()
  retrying.value = false
  working.value = false
  if (outcome === 'sign-in-again') failure.value = 'Could not confirm your sign-in. Try again.'
}

async function signInWithPasskey() {
  if (working.value) return
  const before = session.account?.id
  working.value = true
  failure.value = null
  const result = await session.signIn()
  working.value = false
  await handleSignedInAgain(result, before)
}

async function signInWithPassword() {
  if (working.value) return
  const before = session.account?.id
  working.value = true
  failure.value = null
  const result = await session.signInWithPassword(session.account?.email ?? '', password.value)
  working.value = false
  await handleSignedInAgain(result, before)
}
</script>

<template>
  <AppDialog v-model:open="open" title="Sign in again" description="For your safety, sign in again to continue.">
    <div class="grid gap-3">
      <AppButton v-if="passkeys" label="Use a passkey" icon="lucide:key-round" :loading="working" @click="signInWithPasskey" />
      <form v-if="methods.hasPassword" class="grid gap-3" @submit.prevent="signInWithPassword">
        <AppField :model-value="session.account?.email ?? ''" label="Email" type="email" name="email" readonly />
        <AppField v-model="password" label="Password" type="password" name="password" autocomplete="current-password" />
        <AppButton type="submit" label="Use your password" variant="secondary" :loading="working" />
      </form>
      <AppButton v-if="methods.googleLinked" label="Continue with Google" variant="secondary" external :to="googleReturn" />
    </div>
    <template #actions>
      <AppButton label="Cancel" variant="secondary" :disabled="retrying" @click="open = false" />
    </template>
  </AppDialog>
</template>
