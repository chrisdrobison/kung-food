<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { findPanelControl } from '@/features/account/findPanelControl'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { linkGoogleUrl } from './googleSignIn'
import { useProvidersStore } from './useProvidersStore'
import { useSignInMethodsStore } from './useSignInMethodsStore'

const props = defineProps<{ blocked: boolean }>()

const providers = useProvidersStore()
const methods = useSignInMethodsStore()
const removing = ref<string | null>(null)
const working = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem, 'Could not remove Google')

const logins = computed(() => methods.methods?.externalLogins.filter((login) => login.provider === 'google') ?? [])
const onlyWayIn = computed(
  () => Number(methods.methods?.passkeys ?? 0) === 0 && (methods.methods?.externalLogins.length ?? 0) === 1 && !methods.hasPassword,
)
const open = computed({
  get: () => removing.value !== null,
  set: (value: boolean) => {
    if (!value) removing.value = null
  },
})

onMounted(() => void providers.load())

let removed = false

const focusAfterRemoving = () => {
  if (!removed) return null
  removed = false
  return findPanelControl('[data-google-remove]', '[data-google-link]', '[data-password-change]', '[data-password-set]')
}

async function remove() {
  const subject = removing.value
  if (!subject || working.value || props.blocked) return
  working.value = true
  problem.value = null
  try {
    await methods.unlinkGoogle(subject)
    removed = true
  } catch (error) {
    problem.value = toFailure(error).message
  } finally {
    working.value = false
    removing.value = null
  }
}
</script>

<template>
  <template v-if="logins.length">
    <li v-for="login in logins" :key="login.subject" class="flex min-h-[3.375rem] flex-wrap items-center justify-between gap-2 py-2" data-google-login>
      <span class="min-w-0">
        <span class="block font-semibold">Google</span>
        <span class="block text-ink-muted">Linked</span>
        <span v-if="onlyWayIn" class="block text-sm text-ink-muted" data-google-only>It is your only way to sign in.</span>
        <span v-else-if="blocked" class="block text-sm text-ink-muted" data-google-offline>Removing needs a connection.</span>
      </span>
      <AppButton
        v-if="!onlyWayIn && !blocked"
        variant="quiet"
        small
        class="ml-auto text-tone-bad-ink"
        label="Remove"
        aria-label="Remove Google"
        :disabled="working"
        data-google-remove
        @click="((problem = null), (removing = login.subject))"
      />
    </li>
  </template>
  <li v-else class="flex min-h-[3.375rem] flex-wrap items-center justify-between gap-2 py-2">
    <span class="min-w-0">
      <span class="block font-semibold">Google</span>
      <span v-if="!providers.google" class="block text-ink-muted">Not set up on this server</span>
    </span>
    <template v-if="providers.google">
      <AppButton v-if="blocked" class="ml-auto" variant="secondary" small label="Link Google" disabled />
      <AppButton v-else class="ml-auto" variant="secondary" small label="Link Google" external :to="linkGoogleUrl()" data-google-link />
    </template>
  </li>
  <AppDialog v-model:open="open" title="Remove Google sign-in?" :focus-after-close="focusAfterRemoving">
    <p>You will no longer be able to sign in with this Google account.</p>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" data-google-cancel @click="removing = null" />
      <AppButton variant="danger" label="Remove" :loading="working" data-google-confirm @click="remove" />
    </template>
  </AppDialog>
</template>
