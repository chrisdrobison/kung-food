<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import ContinueWithGoogle from '@/features/session/ContinueWithGoogle.vue'
import { focusFirstError } from '@/features/session/focusFirstError'
import { passkeysSupported, unsupportedMessage } from '@/features/session/passkeys'
import { returnTarget } from '@/features/session/sessionGuard'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'

const session = useSessionStore()
const route = useRoute()
const router = useRouter()
const form = ref<HTMLElement | null>(null)
const email = ref('')
const displayName = ref('')
const emailError = ref<string>()
const nameError = ref<string>()
const failure = ref<string | null>(null)
const working = ref(false)
const passwordForm = ref<HTMLElement | null>(null)
const password = ref('')
const passwordError = ref<string>()
const passwordFailure = ref<string | null>(null)
const passwordWorking = ref(false)
const supported = passkeysSupported()
const carried = computed(() => (typeof route.query.redirect === 'string' ? { redirect: route.query.redirect } : {}))

async function submit() {
  failure.value = null
  emailError.value = email.value.trim() ? undefined : 'Enter your email address.'
  nameError.value = displayName.value.trim() ? undefined : 'Enter the name your household calls you.'
  if (emailError.value || nameError.value) return focusFirstError(form.value)

  working.value = true
  const result = await session.register(email.value.trim(), displayName.value.trim())
  working.value = false
  if (!result) return router.replace(returnTarget(route))
  if (result.field === 'email') emailError.value = result.message
  else if (result.field === 'displayName') nameError.value = result.message
  else failure.value = result.message
  await focusFirstError(form.value)
}

async function submitPassword() {
  passwordFailure.value = null
  passwordError.value = undefined
  emailError.value = email.value.trim() ? undefined : 'Enter your email address.'
  nameError.value = displayName.value.trim() ? undefined : 'Enter the name your household calls you.'
  if (emailError.value || nameError.value) return focusFirstError(form.value)

  passwordWorking.value = true
  const result = await session.registerWithPassword(email.value.trim(), displayName.value.trim(), password.value)
  passwordWorking.value = false
  if (!result) return router.replace(returnTarget(route))
  if (result.field === 'email') emailError.value = result.message
  else if (result.field === 'displayName') nameError.value = result.message
  else if (result.field === 'password') passwordError.value = result.message
  else passwordFailure.value = result.message
  await focusFirstError(result.field === 'password' || !result.field ? passwordForm.value : form.value)
}
</script>

<template>
  <div class="mx-auto flex min-h-dvh max-w-sm flex-col justify-center gap-6 p-4 sm:p-6">
    <div>
      <p class="font-heading text-xl font-semibold">Kung Food</p>
      <h1 class="mt-4 text-2xl font-semibold">Create your account</h1>
    </div>

    <form ref="form" class="space-y-4" novalidate @submit.prevent="submit">
      <AppAlert v-if="!supported" tone="caution">{{ unsupportedMessage }}</AppAlert>
      <AppAlert v-else-if="session.status === 'unreachable'" tone="caution" title="You are offline">
        Creating an account needs a connection.
      </AppAlert>
      <AppField
        v-model="email"
        label="Email"
        type="email"
        name="email"
        autocomplete="email"
        required
        :error="emailError"
      />
      <AppField
        v-model="displayName"
        label="Your name"
        name="name"
        autocomplete="name"
        required
        :error="nameError"
      />
      <AppAlert v-if="failure" title="Could not create your account">{{ failure }}</AppAlert>
      <AppButton
        class="w-full"
        type="submit"
        label="Create account with a passkey"
        icon="lucide:key-round"
        :loading="working"
        :disabled="!supported"
      />
    </form>

    <form ref="passwordForm" class="space-y-4" novalidate @submit.prevent="submitPassword">
      <AppField
        v-model="password"
        label="Password"
        type="password"
        name="password"
        autocomplete="new-password"
        hint="At least 12 characters."
        :error="passwordError"
      />
      <AppAlert v-if="passwordFailure" title="Could not create your account">{{ passwordFailure }}</AppAlert>
      <AppButton
        class="w-full"
        type="submit"
        variant="secondary"
        label="Create account with a password"
        :loading="passwordWorking"
      />
    </form>

    <ContinueWithGoogle />

    <p class="text-ink-muted">
      Already have an account?
      <RouterLink :to="{ name: 'sign-in', query: carried }" class="inline-flex min-h-(--kf-hit) items-center font-medium text-primary underline">
        Sign in
      </RouterLink>
    </p>
  </div>
</template>
