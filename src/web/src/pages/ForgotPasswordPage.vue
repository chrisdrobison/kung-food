<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { RouterLink } from 'vue-router'
import EntryPage from '@/features/session/EntryPage.vue'
import { entryLinkClass } from '@/features/session/entryLinkClass'
import { focusFirstError } from '@/features/session/focusFirstError'
import { requestPasswordReset } from '@/features/session/passwordReset'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'

const form = ref<HTMLElement | null>(null)
const heading = ref<HTMLElement | null>(null)
const email = ref('')
const emailError = ref<string>()
const failure = ref<string | null>(null)
useErrorToast(failure, 'Could not send the link')
const offline = ref(false)
const working = ref(false)
const sentTo = ref<string | null>(null)

async function submit() {
  const address = email.value.trim()
  emailError.value = address ? undefined : 'Enter your email address.'
  if (emailError.value) return focusFirstError(form.value)
  working.value = true
  failure.value = null
  offline.value = false
  const result = await requestPasswordReset(address)
  working.value = false
  if (!result) {
    sentTo.value = address
    await nextTick()
    heading.value?.focus()
    return
  }
  if (result.offline) offline.value = true
  else failure.value = result.message
}

async function startOver() {
  sentTo.value = null
  email.value = ''
  await nextTick()
  form.value?.querySelector('input')?.focus()
}
</script>

<template>
  <EntryPage>
    <h1 ref="heading" tabindex="-1" class="text-title font-semibold outline-none">
      {{ sentTo ? 'Check your email' : 'Forgot password' }}
    </h1>

    <template v-if="sentTo">
      <p class="text-[1.0625rem]">If {{ sentTo }} has an account, a link is on its way.</p>
      <div class="flex flex-col items-start gap-1">
        <button type="button" :class="entryLinkClass" @click="startOver">Send it to another address</button>
        <RouterLink :to="{ name: 'sign-in' }" :class="entryLinkClass">Back to sign in</RouterLink>
      </div>
    </template>

    <template v-else>
      <form ref="form" class="flex flex-col gap-4" novalidate @submit.prevent="submit">
        <AppAlert v-if="offline" tone="caution" icon="lucide:wifi-off">
          <strong>You are offline.</strong> Sending needs a connection.
        </AppAlert>
        <AppField v-model="email" label="Email" type="email" name="email" autocomplete="email" :error="emailError" />
        <AppButton class="w-full" type="submit" label="Send reset link" :loading="working" />
      </form>
      <RouterLink :to="{ name: 'sign-in' }" :class="[entryLinkClass, 'self-start']">Back to sign in</RouterLink>
    </template>
  </EntryPage>
</template>
