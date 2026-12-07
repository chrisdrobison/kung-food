<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import ContinueWithGoogle from '@/features/session/ContinueWithGoogle.vue'
import { focusFirstError } from '@/features/session/focusFirstError'
import { googleProblemIn } from '@/features/session/googleSignIn'
import { passkeysSupported, unsupportedMessage } from '@/features/session/passkeys'
import { returnTarget } from '@/features/session/sessionGuard'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const session = useSessionStore()
const route = useRoute()
const router = useRouter()
const form = ref<HTMLElement | null>(null)
const failure = ref<string | null>(null)
const working = ref(false)
const supported = passkeysSupported()
const carried = computed(() => (typeof route.query.redirect === 'string' ? { redirect: route.query.redirect } : {}))
const notice = ref<HTMLElement | null>(null)
const refused = computed(() => googleProblemIn(route))

onMounted(() => {
  if (refused.value) void focusFirstError(notice.value)
})

async function submit() {
  working.value = true
  failure.value = null
  const result = await session.signIn()
  working.value = false
  if (!result) return router.replace(returnTarget(route))
  failure.value = result.message
  await focusFirstError(form.value)
}
</script>

<template>
  <div class="mx-auto flex min-h-dvh max-w-sm flex-col justify-center gap-6 p-4 sm:p-6">
    <div>
      <p class="font-heading text-xl font-semibold">Kung Food</p>
      <h1 class="mt-4 text-2xl font-semibold">Sign in</h1>
      <p class="mt-2 text-ink-muted">Use the passkey saved on this device. You will not need a password.</p>
    </div>

    <div v-if="refused" ref="notice">
      <AppAlert :title="refused.title">{{ refused.message }}</AppAlert>
    </div>

    <form ref="form" class="space-y-4" novalidate @submit.prevent="submit">
      <AppAlert v-if="!supported" tone="caution">{{ unsupportedMessage }}</AppAlert>
      <AppAlert v-else-if="session.status === 'unreachable'" tone="caution" title="You are offline">
        Signing in needs a connection. Kung Food will check again when you are back online.
      </AppAlert>
      <AppAlert v-if="failure" title="Could not sign you in">{{ failure }}</AppAlert>
      <AppButton
        class="w-full"
        type="submit"
        label="Sign in with a passkey"
        icon="lucide:key-round"
        :loading="working"
        :disabled="!supported"
      />
    </form>

    <ContinueWithGoogle />

    <p class="text-ink-muted">
      New here?
      <RouterLink :to="{ name: 'register', query: carried }" class="font-medium text-primary underline">
        Create an account
      </RouterLink>
    </p>
  </div>
</template>
