<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import AccountSection from '@/features/account/AccountSection.vue'
import { provideOpenForm } from '@/features/account/openForm'
import DeleteAccountSection from '@/features/account/DeleteAccountSection.vue'
import DownloadEverything from '@/features/export/DownloadEverything.vue'
import DeleteHouseholdSection from '@/features/household/DeleteHouseholdSection.vue'
import EatersSection from '@/features/household/EatersSection.vue'
import HouseholdSection from '@/features/household/HouseholdSection.vue'
import { useEaters } from '@/features/household/useEaters'
import { useAccountHousehold } from '@/features/household/useAccountHousehold'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import ConnectClaudeSection from '@/features/mcp/ConnectClaudeSection.vue'
import OAuthConnectionsSection from '@/features/mcp/OAuthConnectionsSection.vue'
import ModelUsageSection from '@/features/models/ModelUsageSection.vue'
import GoogleSignInRows from '@/features/session/GoogleSignInRows.vue'
import PasswordRow from '@/features/session/PasswordRow.vue'
import { findGoogleProblem } from '@/features/session/googleSignIn'
import { useSessionStore } from '@/features/session/useSessionStore'
import { useSignInMethodsStore } from '@/features/session/useSignInMethodsStore'
import StorageSection from '@/features/storage/StorageSection.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppThemeToggle from '@/ui/AppThemeToggle.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'

const openForm = provideOpenForm()

const session = useSessionStore()
const methods = useSignInMethodsStore()
const household = useHouseholdStore()
const roster = useEaters()
const current = useAccountHousehold()
const route = useRoute()
const router = useRouter()
const toast = useAppToast()
const signOutFailure = ref<string | null>(null)
useErrorToast(signOutFailure)
const signingOut = ref(false)
const switches = ref(0)

const passkeys = computed(() => Number(methods.methods?.passkeys ?? 0))
const passkeyWords = computed(() => (passkeys.value === 1 ? '1 passkey' : `${passkeys.value} passkeys`))

watch(
  () => household.householdId,
  (next, previous) => {
    if (!previous || !next || next === previous) return
    openForm.value = null
    switches.value += 1
    roster.eaters = null
    void roster.load()
  },
)

async function signOut() {
  signingOut.value = true
  signOutFailure.value = null
  signOutFailure.value = (await session.signOut())?.message ?? null
  signingOut.value = false
}

onMounted(async () => {
  const refused = findGoogleProblem(route)
  if (refused) toast.fail(refused.message, refused.title)
  void household.resolve().catch(() => undefined)
  void roster.load()
  void current.load()
  await methods.load()
  if (route.query.linked === 'google' && methods.googleLinked) {
    toast.say('Google is linked.')
    await router.replace({ query: { ...route.query, linked: undefined } })
  }
})
</script>

<template>
  <div class="max-w-[55rem] p-4 md:p-6">
    <header class="flex flex-wrap items-start justify-between gap-3">
      <div class="min-w-0 flex-1 basis-56">
        <h1 class="text-title font-semibold">Your account</h1>
        <p v-if="session.account" class="text-ink-muted break-words">{{ session.account.displayName }}, {{ session.account.email }}</p>
      </div>
      <div class="flex shrink-0 gap-2">
        <AppButton v-if="session.isInstanceAdmin" variant="secondary" label="Admin" icon="lucide:shield" to="/admin" />
        <AppButton variant="secondary" label="Sign out" icon="lucide:log-out" :loading="signingOut" @click="signOut" />
      </div>
    </header>

    <div class="mt-4">
      <HouseholdSection :view="current" :offline="methods.failed" />

      <EatersSection :key="switches" :roster="roster" :offline="methods.failed" />

      <AccountSection id="sign-in-methods" title="Ways to sign in">
        <AppAlert v-if="methods.failed" tone="caution">Could not load your sign-in methods. Check your connection and reload.</AppAlert>
        <AccountRows v-else-if="methods.methods">
          <AccountRow name="Passkeys">{{ passkeyWords }}</AccountRow>
          <PasswordRow />
          <GoogleSignInRows />
        </AccountRows>
      </AccountSection>

      <OAuthConnectionsSection />
      <ConnectClaudeSection :key="switches" />

      <AccountSection id="appearance" title="Appearance">
        <AccountRows>
          <AccountRow name="Theme"><AppThemeToggle /></AccountRow>
        </AccountRows>
      </AccountSection>

      <ModelUsageSection :key="switches" />

      <StorageSection :key="switches" />

      <DownloadEverything :key="switches" :offline="methods.failed" />

      <DeleteHouseholdSection :view="current" :offline="methods.failed" />

      <DeleteAccountSection :offline="methods.failed" />
    </div>
  </div>
</template>
