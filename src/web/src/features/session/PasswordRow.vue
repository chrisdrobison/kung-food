<script setup lang="ts">
import { computed, ref } from 'vue'
import { findPanelControl } from '@/features/account/findPanelControl'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { useSignInMethodsStore } from './useSignInMethodsStore'

const props = defineProps<{ blocked: boolean }>()

const emit = defineEmits<{ edit: [mode: 'set' | 'change'] }>()

const methods = useSignInMethodsStore()
const asking = ref(false)
const working = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)

const hasPassword = computed(() => methods.hasPassword)
const onlyWayIn = computed(
  () => hasPassword.value && Number(methods.methods?.passkeys ?? 0) === 0 && (methods.methods?.externalLogins.length ?? 0) === 0,
)

function askToRemove() {
  failure.value = null
  asking.value = true
}

let removed = false

const focusAfterRemoving = () => {
  if (!removed) return null
  removed = false
  return findPanelControl('[data-password-set]')
}

async function remove() {
  if (working.value || props.blocked) return
  working.value = true
  failure.value = null
  try {
    await methods.removePassword()
    removed = true
  } catch (error) {
    failure.value = toFailure(error).message
  } finally {
    working.value = false
    asking.value = false
  }
}
</script>

<template>
  <li class="flex min-h-[3.375rem] flex-wrap items-center justify-between gap-2 py-2" data-password>
    <span class="min-w-0">
      <span class="block font-semibold">Password</span>
      <span class="block text-ink-muted">{{ hasPassword ? 'Set' : 'Not set' }}</span>
      <span v-if="onlyWayIn" class="block text-sm text-ink-muted" data-password-only>It is your only way to sign in.</span>
      <span v-if="blocked" class="block text-sm text-ink-muted" data-password-offline>Changing needs a connection.</span>
    </span>
    <span v-if="!blocked" class="ml-auto flex gap-2">
      <template v-if="hasPassword">
        <AppButton variant="secondary" small label="Change" aria-label="Change password" data-password-change @click="emit('edit', 'change')" />
        <AppButton v-if="!onlyWayIn" variant="quiet" small class="text-tone-bad-ink" label="Remove" aria-label="Remove password" data-password-remove @click="askToRemove" />
      </template>
      <AppButton v-else variant="secondary" small label="Set a password" data-password-set @click="emit('edit', 'set')" />
    </span>
    <AppDialog v-model:open="asking" title="Remove password?" :focus-after-close="focusAfterRemoving">
      <p>You will no longer be able to sign in with a password.</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-password-cancel @click="asking = false" />
        <AppButton variant="danger" label="Remove" :loading="working" data-password-confirm @click="remove" />
      </template>
    </AppDialog>
  </li>
</template>
