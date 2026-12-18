<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { focusFirstError } from '@/features/session/focusFirstError'
import { requestPasswordReset } from '@/features/session/passwordReset'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'

const form = ref<HTMLElement | null>(null)
const email = ref('')
const failure = ref<string | null>(null)
const offline = ref(false)
const working = ref(false)
const sent = ref(false)

async function submit() {
  working.value = true
  failure.value = null
  offline.value = false
  const result = await requestPasswordReset(email.value.trim())
  working.value = false
  if (!result) {
    sent.value = true
    return
  }
  if (result.offline) offline.value = true
  else failure.value = result.message
  await focusFirstError(form.value)
}
</script>

<template>
  <div class="mx-auto flex min-h-dvh max-w-sm flex-col justify-center gap-6 p-4 sm:p-6">
    <div>
      <p class="font-heading text-xl font-semibold">Kung Food</p>
      <h1 class="mt-4 text-2xl font-semibold">Forgot password</h1>
    </div>

    <AppAlert v-if="sent" tone="good" title="Check your email">
      If an account uses that email, a link to set a new password is on its way.
    </AppAlert>

    <form v-else ref="form" class="space-y-4" novalidate @submit.prevent="submit">
      <AppAlert v-if="offline" tone="caution" title="You are offline">Sending needs a connection.</AppAlert>
      <AppAlert v-if="failure" title="Could not send the link">{{ failure }}</AppAlert>
      <AppField v-model="email" label="Email" type="email" name="email" autocomplete="email" />
      <AppButton class="w-full" type="submit" label="Send reset link" :loading="working" />
    </form>

    <p>
      <RouterLink
        :to="{ name: 'sign-in' }"
        class="inline-flex min-h-(--kf-hit) items-center font-medium text-primary underline"
      >
        Back to sign in
      </RouterLink>
    </p>
  </div>
</template>
