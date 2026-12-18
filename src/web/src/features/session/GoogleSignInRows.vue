<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AccountRow from '@/features/account/AccountRow.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu from '@/ui/AppMenu.vue'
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
    <AccountRow v-for="login in logins" :key="login.subject" name="Google" data-google-login>
      Linked
      <span v-if="onlyWayIn" class="block text-sm" data-google-only>It is your only way to sign in.</span>
      <span v-else-if="!online" class="block text-sm" data-google-offline>Removing needs a connection.</span>
      <template v-if="!onlyWayIn && online" #action>
        <AppMenu
          label="More for Google"
          :items="[{ label: 'Remove', danger: true, disabled: working, data: { 'data-google-remove': '' }, onSelect: () => ((problem = null), (removing = login.subject)) }]"
        >
          <template #trigger><AppIconButton icon="lucide:ellipsis" label="More for Google" /></template>
        </AppMenu>
      </template>
    </AccountRow>
  </template>
  <AccountRow v-else name="Google">
    <template v-if="!providers.google">Not set up on this server</template>
    <template v-if="providers.google" #action>
      <AppButton variant="secondary" label="Link Google" external :to="linkGoogleUrl()" />
    </template>
  </AccountRow>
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
