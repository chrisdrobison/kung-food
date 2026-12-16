<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { linkGoogleUrl } from './googleSignIn'
import { useProvidersStore } from './useProvidersStore'
import { useSignInMethodsStore } from './useSignInMethodsStore'

const providers = useProvidersStore()
const methods = useSignInMethodsStore()
const online = useOnline()
const removing = ref<string | null>(null)
const working = ref(false)
const problem = ref<string | null>(null)

const logins = computed(() => methods.methods?.externalLogins.filter((login) => login.provider === 'google') ?? [])
const onlyWayIn = computed(() => Number(methods.methods?.passkeys ?? 0) === 0 && (methods.methods?.externalLogins.length ?? 0) === 1)
const open = computed({
  get: () => removing.value !== null,
  set: (value: boolean) => {
    if (!value) removing.value = null
  },
})
const linkedOn = (at: string) => new Date(at).toLocaleDateString(undefined, { dateStyle: 'medium' })

onMounted(() => void providers.load())

async function remove() {
  const subject = removing.value
  if (!subject || working.value || !online.value) return
  working.value = true
  problem.value = null
  try {
    await methods.unlinkGoogle(subject)
  } catch (error) {
    problem.value = failureOf(error).message
  } finally {
    working.value = false
    removing.value = null
  }
}
</script>

<template>
  <template v-if="logins.length">
    <li v-for="login in logins" :key="login.subject" class="flex min-h-(--kf-target) flex-wrap items-center justify-between gap-3 py-3" data-google-login>
      <span>
        Google
        <span class="block text-sm text-ink-muted">Linked {{ linkedOn(login.linkedAt) }}</span>
      </span>
      <p v-if="onlyWayIn" class="text-sm text-ink-muted" data-google-only>It is your only way to sign in.</p>
      <p v-else-if="!online" class="text-sm text-ink-muted" data-google-offline>Removing needs a connection.</p>
      <AppButton
        v-else
        variant="secondary"
        label="Remove"
        aria-label="Remove Google sign-in"
        :disabled="working"
        data-google-remove
        @click="((problem = null), (removing = login.subject))"
      />
    </li>
  </template>
  <li v-else class="flex min-h-(--kf-target) flex-wrap items-center justify-between gap-3 py-3">
    <span>Google</span>
    <AppButton v-if="providers.google" variant="secondary" label="Link Google" external :to="linkGoogleUrl()" />
    <AppChip v-else label="Not set up on this server" />
  </li>
  <li v-if="problem" class="list-none py-3">
    <AppAlert tone="caution" title="Could not remove Google" data-google-problem>{{ problem }}</AppAlert>
  </li>
  <AppDialog v-model:open="open" title="Remove Google sign-in?">
    <p>You will no longer be able to sign in with this Google account.</p>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" data-google-cancel @click="removing = null" />
      <AppButton variant="danger" label="Remove" :loading="working" data-google-confirm @click="remove" />
    </template>
  </AppDialog>
</template>
