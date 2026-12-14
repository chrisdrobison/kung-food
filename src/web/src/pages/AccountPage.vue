<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import DownloadEverything from '@/features/export/DownloadEverything.vue'
import EaterFoods from '@/features/household/EaterFoods.vue'
import EatersSection from '@/features/household/EatersSection.vue'
import HouseholdSection from '@/features/household/HouseholdSection.vue'
import { useEaters } from '@/features/household/useEaters'
import { useHousehold } from '@/features/household/useHousehold'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import ConnectClaudeSection from '@/features/mcp/ConnectClaudeSection.vue'
import ModelUsageSection from '@/features/models/ModelUsageSection.vue'
import { googleProblemIn, linkGoogleUrl } from '@/features/session/googleSignIn'
import { useProvidersStore } from '@/features/session/useProvidersStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import { useSignInMethodsStore } from '@/features/session/useSignInMethodsStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppThemeToggle from '@/ui/AppThemeToggle.vue'

const session = useSessionStore()
const providers = useProvidersStore()
const methods = useSignInMethodsStore()
const household = useHouseholdStore()
const roster = useEaters()
const current = useHousehold()
const route = useRoute()
const notice = ref<HTMLElement | null>(null)
const signOutFailure = ref<string | null>(null)
const signingOut = ref(false)
const switches = ref(0)

const refused = computed(() => googleProblemIn(route))
const linked = computed(() => route.query.linked === 'google' && methods.googleLinked)
const passkeys = computed(() => Number(methods.methods?.passkeys ?? 0))

watch(
  () => household.householdId,
  (next, previous) => {
    if (!previous || !next || next === previous) return
    switches.value += 1
    roster.eaters = null
    void roster.load()
  },
)

async function signOut() {
  signingOut.value = true
  signOutFailure.value = (await session.signOut())?.message ?? null
  signingOut.value = false
}

onMounted(async () => {
  void providers.load()
  void household.resolve().catch(() => undefined)
  void roster.load()
  void current.load()
  await methods.load()
  await nextTick()
  const message = notice.value?.querySelector<HTMLElement>('[role]')
  if (!message) return
  message.tabIndex = -1
  message.focus()
})
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">Your account</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />

    <div class="mt-4 max-w-xl space-y-4">
      <div v-if="refused || linked" ref="notice">
        <AppAlert v-if="refused" :title="refused.title">{{ refused.message }}</AppAlert>
        <AppAlert v-else tone="good" title="Google is linked">
          You can now sign in with Google or your passkey.
        </AppAlert>
      </div>

      <p v-if="session.account" class="text-ink-muted">
        {{ session.account.displayName }}, {{ session.account.email }}
      </p>

      <section aria-labelledby="sign-in-methods" class="rounded-lg border border-line bg-surface p-4 sm:p-6">
        <h2 id="sign-in-methods" class="text-lg font-semibold">Ways to sign in</h2>

        <AppAlert v-if="methods.failed" tone="caution" class="mt-4">
          Could not load your sign-in methods. Check your connection and reload.
        </AppAlert>

        <ul v-else-if="methods.methods" class="mt-4 divide-y divide-line">
          <li class="flex min-h-11 items-center justify-between gap-3 py-3">
            <span>Passkeys</span>
            <AppChip
              :label="passkeys === 1 ? '1 passkey' : `${passkeys} passkeys`"
              :tone="passkeys > 0 ? 'good' : 'neutral'"
            />
          </li>
          <li class="flex min-h-11 flex-wrap items-center justify-between gap-3 py-3">
            <span>Google</span>
            <AppChip v-if="methods.googleLinked" label="Linked" tone="good" icon="lucide:check" />
            <AppButton
              v-else-if="providers.google"
              variant="secondary"
              label="Link Google"
              external
              :to="linkGoogleUrl()"
            />
            <AppChip v-else label="Not set up on this server" />
          </li>
        </ul>
      </section>

      <HouseholdSection :view="current" :offline="methods.failed" />

      <EatersSection :key="switches" :roster="roster" :offline="methods.failed" />

      <EaterFoods :key="switches" :roster="roster" :offline="methods.failed" />

      <section aria-labelledby="appearance" class="rounded-lg border border-line bg-surface p-4 sm:p-6">
        <h2 id="appearance" class="text-lg font-semibold">Appearance</h2>
        <AppThemeToggle class="mt-4" />
      </section>

      <ModelUsageSection :key="switches" />

      <ConnectClaudeSection :key="switches" />

      <DownloadEverything :key="switches" :offline="methods.failed" />

      <section aria-labelledby="sign-out" class="rounded-lg border border-line bg-surface p-4 sm:p-6">
        <h2 id="sign-out" class="text-lg font-semibold">Sign out</h2>
        <AppAlert v-if="signOutFailure" class="mt-4">{{ signOutFailure }}</AppAlert>
        <AppButton
          class="mt-4"
          variant="secondary"
          label="Sign out"
          icon="lucide:log-out"
          :loading="signingOut"
          @click="signOut"
        />
      </section>
    </div>
  </div>
</template>
