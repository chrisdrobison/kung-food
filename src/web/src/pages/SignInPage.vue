<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { focusFirstError } from '@/features/session/focusFirstError'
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

    <p class="text-ink-muted">
      New here?
      <RouterLink :to="{ name: 'register', query: route.query }" class="font-medium text-primary underline">
        Create an account
      </RouterLink>
    </p>
  </div>
</template>
