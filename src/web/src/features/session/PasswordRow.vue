<script setup lang="ts">
import { computed, ref } from 'vue'
import { ApiProblem } from '@/api'
import AccountRow from '@/features/account/AccountRow.vue'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { focusFirstError } from './focusFirstError'
import { useSignInMethodsStore } from './useSignInMethodsStore'

type Mode = 'set' | 'change' | 'remove'

const methods = useSignInMethodsStore()
const online = useOnline()
const mode = ref<Mode | null>(null)
const form = ref<HTMLElement | null>(null)
const current = ref('')
const next = ref('')
const currentError = ref<string>()
const nextError = ref<string>()
const failure = ref<string | null>(null)
const working = ref(false)

const hasPassword = computed(() => methods.hasPassword)
const onlyWayIn = computed(
  () => hasPassword.value && Number(methods.methods?.passkeys ?? 0) === 0 && (methods.methods?.externalLogins.length ?? 0) === 0,
)
const open = computed({
  get: () => mode.value !== null,
  set: (value: boolean) => {
    if (!value) mode.value = null
  },
})
const title = computed(() => ({ set: 'Set a password', change: 'Change password', remove: 'Remove password?' })[mode.value ?? 'set'])
const items = computed(() => {
  const change: MenuItem = { label: 'Change', data: { 'data-password-change': '' }, onSelect: () => show('change') }
  const remove: MenuItem = { label: 'Remove', danger: true, data: { 'data-password-remove': '' }, onSelect: () => show('remove') }
  return onlyWayIn.value ? [change] : [change, remove]
})

function show(next_: Mode) {
  current.value = ''
  next.value = ''
  currentError.value = undefined
  nextError.value = undefined
  failure.value = null
  mode.value = next_
}

async function save() {
  if (working.value || !online.value || !mode.value) return
  working.value = true
  currentError.value = nextError.value = undefined
  failure.value = null
  try {
    if (mode.value === 'remove') await methods.removePassword()
    else await methods.setPassword(mode.value === 'change' ? current.value : null, next.value)
    mode.value = null
  } catch (error) {
    const type = error instanceof ApiProblem ? error.type : undefined
    if (type === 'urn:kungfood:problem:current-password-wrong') currentError.value = 'That is not your current password.'
    else if (type === 'urn:kungfood:problem:password-invalid') nextError.value = failureOf(error).message
    else failure.value = failureOf(error).message
    await focusFirstError(form.value)
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AccountRow name="Password" data-password>
    {{ hasPassword ? 'Set' : 'Not set' }}
    <span v-if="onlyWayIn" class="block text-sm" data-password-only>It is your only way to sign in.</span>
    <span v-if="!online" class="block text-sm" data-password-offline>Changing needs a connection.</span>
    <template v-if="online" #action>
      <AppMenu v-if="hasPassword" label="More for Password" :items="items">
        <template #trigger><AppIconButton icon="lucide:ellipsis" label="More for Password" /></template>
      </AppMenu>
      <AppButton v-else variant="secondary" label="Set a password" data-password-set @click="show('set')" />
    </template>
  </AccountRow>
  <AppDialog v-model:open="open" :title="title">
    <p v-if="mode === 'remove'">You will no longer be able to sign in with a password.</p>
    <form v-else id="password-form" ref="form" class="space-y-4" novalidate @submit.prevent="save">
      <AppField
        v-if="mode === 'change'"
        v-model="current"
        label="Current password"
        type="password"
        name="current-password"
        autocomplete="current-password"
        :error="currentError"
      />
      <AppField
        v-model="next"
        label="New password"
        type="password"
        name="new-password"
        autocomplete="new-password"
        :hint="mode === 'set' ? 'At least 12 characters.' : undefined"
        :error="nextError"
      />
      <AppAlert v-if="failure" data-password-problem>{{ failure }}</AppAlert>
    </form>
    <AppAlert v-if="mode === 'remove' && failure" class="mt-3" data-password-problem>{{ failure }}</AppAlert>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" data-password-cancel @click="mode = null" />
      <AppButton
        v-if="mode === 'remove'"
        variant="danger"
        label="Remove"
        :loading="working"
        data-password-confirm
        @click="save"
      />
      <AppButton v-else type="submit" form="password-form" label="Save" :loading="working" data-password-confirm />
    </template>
  </AppDialog>
</template>
