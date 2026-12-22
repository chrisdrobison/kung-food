<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { focusFirstError } from '@/features/session/focusFirstError'
import { setNewPassword } from '@/features/session/passwordReset'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'

const router = useRouter()
const form = ref<HTMLElement | null>(null)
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
    return
  }
  if (result.field === 'password') passwordError.value = result.message
  else failure.value = result.message
  await focusFirstError(form.value)
}
</script>

<template>
  <div class="mx-auto flex min-h-dvh max-w-sm flex-col justify-center gap-6 p-4 sm:p-6">
    <div>
      <p class="font-heading text-xl font-semibold">Kung Food</p>
      <h1 class="mt-4 text-2xl font-semibold">Set a new password</h1>
    </div>

    <template v-if="unusable">
      <AppAlert title="This link no longer works">Ask for a new one.</AppAlert>
      <p>
        <RouterLink
          :to="{ name: 'forgot-password' }"
          class="inline-flex min-h-(--kf-hit) items-center font-medium text-primary underline"
        >
          Forgot password
        </RouterLink>
      </p>
    </template>

    <form v-else ref="form" class="space-y-4" novalidate @submit.prevent="submit">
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
  </div>
</template>
