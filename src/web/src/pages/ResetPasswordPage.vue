<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { useRouter } from 'vue-router'
import EntryPage from '@/features/session/EntryPage.vue'
import { focusFirstError } from '@/features/session/focusFirstError'
import { setNewPassword } from '@/features/session/passwordReset'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'

const router = useRouter()
const form = ref<HTMLElement | null>(null)
const heading = ref<HTMLElement | null>(null)
const token = ref(window.location.hash.replace(/^#/, ''))
const password = ref('')
const passwordError = ref<string>()
const failure = ref<string | null>(null)
useErrorToast(failure, 'Could not save your password')
const working = ref(false)
const unusable = ref(!token.value)

window.history.replaceState(window.history.state, '', window.location.pathname + window.location.search)

async function submit() {
  working.value = true
  failure.value = null
  passwordError.value = undefined
  const result = await setNewPassword(token.value, password.value)
  working.value = false
  if (!result) return router.replace({ name: 'sign-in', query: { notice: 'password-changed' } })
  if (result.unusable) {
    unusable.value = true
    await nextTick()
    heading.value?.focus()
    return
  }
  if (result.field === 'password') passwordError.value = result.message
  else failure.value = result.message
  await focusFirstError(form.value)
}
</script>

<template>
  <EntryPage>
    <h1 ref="heading" tabindex="-1" class="text-title font-semibold outline-none">
      {{ unusable ? 'This link no longer works' : 'Set a new password' }}
    </h1>

    <AppButton v-if="unusable" class="w-full" label="Get a new link" :to="{ name: 'forgot-password' }" />

    <form v-else ref="form" class="flex flex-col gap-4" novalidate @submit.prevent="submit">
      <AppField
        v-model="password"
        label="New password"
        type="password"
        name="password"
        autocomplete="new-password"
        hint="At least 12 characters."
        :error="passwordError"
      />
      <AppButton class="w-full" type="submit" label="Save password" :loading="working" />
    </form>
  </EntryPage>
</template>
