<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef } from 'vue'
import { ApiProblem } from '@/api'
import PanelFoot from '@/features/account/PanelFoot.vue'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useAppToast } from '@/ui/useAppToast'
import { focusFirstError } from './focusFirstError'
import { useSignInMethodsStore } from './useSignInMethodsStore'

const props = defineProps<{ mode: 'set' | 'change'; blocked: boolean }>()

const emit = defineEmits<{ close: [] }>()

const methods = useSignInMethodsStore()
const toast = useAppToast()
const form = useTemplateRef<HTMLElement>('form')
const current = ref('')
const next = ref('')
const currentError = ref<string>()
const nextError = ref<string>()
const working = ref(false)
let gone = false

onMounted(async () => {
  await nextTick()
  form.value?.querySelector<HTMLInputElement>('input')?.focus()
})
onBeforeUnmount(() => (gone = true))

async function save() {
  if (working.value || props.blocked) return
  working.value = true
  currentError.value = nextError.value = undefined
  try {
    await methods.setPassword(props.mode === 'change' ? current.value : null, next.value)
    emit('close')
  } catch (error) {
    const type = error instanceof ApiProblem ? error.type : undefined
    if (type === 'urn:kungfood:problem:current-password-wrong') currentError.value = 'That is not your current password.'
    else if (type === 'urn:kungfood:problem:password-invalid') nextError.value = toFailure(error).message
    else toast.fail(toFailure(error).message)
    const atField = currentError.value ?? nextError.value
    if (gone && atField) toast.fail(atField, 'Could not change your password')
    await focusFirstError(form.value)
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div>
    <h3 class="mb-3 text-[1.0625rem] font-bold">{{ mode === 'set' ? 'Set a password' : 'Change password' }}</h3>
    <form id="password-form" ref="form" class="space-y-4" novalidate data-password-form @submit.prevent="save" @keydown.esc.prevent.stop="emit('close')">
      <AppField
        v-if="mode === 'change'"
        v-model="current"
        label="Current password"
        type="password"
        name="current-password"
        autocomplete="current-password"
        :error="currentError"
        :disabled="blocked"
      />
      <AppField
        v-model="next"
        label="New password"
        type="password"
        name="new-password"
        autocomplete="new-password"
        :hint="mode === 'set' ? 'At least 12 characters.' : undefined"
        :error="nextError"
        :disabled="blocked"
      />
    </form>
    <PanelFoot>
      <AppButton variant="secondary" label="Cancel" :disabled="working" data-password-cancel @click="emit('close')" />
      <AppButton class="flex-1" type="submit" form="password-form" label="Save" :disabled="blocked" :loading="working" data-password-confirm />
    </PanelFoot>
  </div>
</template>
