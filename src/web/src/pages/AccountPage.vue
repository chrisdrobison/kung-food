<script setup lang="ts">
import { computed, onMounted, provide, reactive, ref, shallowRef, useTemplateRef, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { EaterDetail } from '@/api'
import { type AccountPanel, buildPanelKey } from '@/features/account/accountPanel'
import AccountRow from '@/features/account/AccountRow.vue'
import DeleteAccountButton from '@/features/account/DeleteAccountButton.vue'
import { panelFootKey } from '@/features/account/panelFoot'
import { describeReading, findReadState } from '@/features/account/readingText'
import { useReading } from '@/features/account/useReading'
import { useArchiveRestore } from '@/features/export/useArchiveRestore'
import { useOnline } from '@/features/export/useOnline'
import YourDataPanel from '@/features/export/YourDataPanel.vue'
import AddPersonPanel from '@/features/household/AddPersonPanel.vue'
import DeleteHouseholdButton from '@/features/household/DeleteHouseholdButton.vue'
import HouseholdPanel from '@/features/household/HouseholdPanel.vue'
import PeopleSection from '@/features/household/PeopleSection.vue'
import PersonPanel from '@/features/household/PersonPanel.vue'
import { useAccountHousehold } from '@/features/household/useAccountHousehold'
import { useEaters } from '@/features/household/useEaters'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { usePersonChanges } from '@/features/household/usePersonChanges'
import { useInvitationBook } from '@/features/invitations/useInvitations'
import { describeConnectedApps } from '@/features/mcp/connectedApps'
import ConnectedAppsPanel from '@/features/mcp/ConnectedAppsPanel.vue'
import { useAccessTokens } from '@/features/mcp/useAccessTokens'
import { useConnections } from '@/features/mcp/useConnections'
import { loadModelUsage } from '@/features/models/modelUsageSource'
import { formatUsageSentence } from '@/features/models/modelUsageText'
import { findGoogleProblem } from '@/features/session/googleSignIn'
import SignInPanel from '@/features/session/SignInPanel.vue'
import { describeSignInWays } from '@/features/session/signInWays'
import { useProvidersStore } from '@/features/session/useProvidersStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import { useSignInMethodsStore } from '@/features/session/useSignInMethodsStore'
import { loadStorageUsed } from '@/features/storage/storageSource'
import { formatStorageUsed } from '@/features/storage/storageText'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import AppThemeToggle from '@/ui/AppThemeToggle.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'

const session = useSessionStore()
const methods = useSignInMethodsStore()
const providers = useProvidersStore()
const household = useHouseholdStore()
const roster = useEaters()
const current = useAccountHousehold()
const changes = usePersonChanges(roster)
const connections = useConnections()
const tokens = useAccessTokens()
const invitations = useInvitationBook()
const usage = useReading(loadModelUsage)
const storage = useReading(loadStorageUsed)
const online = useOnline()
const archive = reactive(useArchiveRestore())
useErrorToast(() => archive.failure?.message)
const wide = useMediaQuery('(min-width: 40rem)')
const route = useRoute()
const router = useRouter()
const toast = useAppToast()
const root = useTemplateRef<HTMLElement>('root')

const signOutFailure = ref<string | null>(null)
useErrorToast(signOutFailure)
const signingOut = ref(false)
const announcement = ref('')

const blocked = computed(() => !online.value)

// One panel for the whole page: what it shows changes, so the page beside it never moves.
const open = ref(false)
const shown = shallowRef<AccountPanel | null>(null)
const footTarget = ref<HTMLElement | null>(null)
provide(panelFootKey, { target: footTarget, close: () => (open.value = false) })

const panelKey = computed(() => (shown.value ? buildPanelKey(shown.value) : ''))
const expanded = computed(() => (open.value ? panelKey.value : null))
const person = computed(() => {
  const panel = shown.value
  return panel?.kind === 'person' ? (roster.eaters?.find((eater) => eater.id === panel.id) ?? null) : null
})
const titles = { add: 'Add someone', household: 'Household', data: 'Your data', 'sign-in': 'Ways to sign in', apps: 'Connected apps' }
const lastPerson = shallowRef<EaterDetail | null>(null)
watch(person, (found) => found && (lastPerson.value = found))
const title = computed(() => {
  if (!shown.value) return ''
  return shown.value.kind === 'person' ? ((person.value ?? lastPerson.value)?.name ?? '') : titles[shown.value.kind]
})
const description = computed(() => (person.value?.hasLogin ? 'Signs in' : undefined))

function show(panel: AccountPanel) {
  shown.value = panel
  open.value = true
}

watch(
  () => shown.value?.kind === 'person' && !!roster.eaters && !person.value,
  (gone) => gone && (open.value = false),
)

const findPanelOpener = () =>
  root.value?.querySelector<HTMLElement>(`[data-account-opens="${panelKey.value}"]`) ??
  root.value?.querySelector<HTMLElement>('[data-account-opens="add"]')

function showAdded(eater: EaterDetail) {
  announcement.value = `${eater.name} was added.`
  if (!open.value || shown.value?.kind !== 'add') return
  if (roster.eaters?.some((listed) => listed.id === eater.id)) show({ kind: 'person', id: eater.id, focusFood: true })
  else open.value = false
}

const householdName = computed(() =>
  describeReading({ value: current.household?.name ?? null, failure: current.failure }, online.value, (name) => name),
)
const storageWords = computed(() => describeReading(storage, online.value, (used) => formatStorageUsed(used.bytes, used.quotaBytes)))
const usageWords = computed(() => describeReading(usage, online.value, formatUsageSentence))
const signInWords = computed(() =>
  describeReading({ value: methods.methods, failure: methods.failed ? 'failed' : null }, online.value, describeSignInWays),
)
const appsWords = computed(() => {
  const apps = connections.list.value
  const made = tokens.list.value
  return describeReading(
    { value: apps && made ? { apps, made } : null, failure: connections.list.failure ?? tokens.list.failure },
    online.value,
    (read) =>
      describeConnectedApps(
        read.apps.map((app) => app.clientHost),
        read.made.length,
      ),
  )
})

const householdReadings = [tokens.list, usage, storage]

function loadMissing() {
  for (const reading of [connections.list, ...householdReadings]) if (reading.value === null) void reading.load()
}

watch(online, (now) => {
  if (!now) return
  loadMissing()
  if (!roster.eaters) void roster.load()
  if (!current.household || current.failure) void current.load()
  if (methods.failed || !methods.methods) void methods.load()
  void providers.load()
  if (!archive.restore) void archive.resume()
})

watch(
  () => household.householdId,
  (next, previous) => {
    if (!previous || !next || next === previous) return
    if (shown.value?.kind === 'person' || shown.value?.kind === 'add') open.value = false
    announcement.value = ''
    roster.reset()
    tokens.reset()
    usage.reset()
    storage.reset()
    invitations.reset()
    archive.reset()
    void roster.load()
    if (online.value) loadMissing()
    if (current.household?.id !== next) void current.load()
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
  void providers.load()
  void roster.load()
  void current.load()
  if (online.value) loadMissing()
  await methods.load()
  if (route.query.linked === 'google' && methods.googleLinked) {
    toast.say('Google is linked.')
    await router.replace({ query: { ...route.query, linked: undefined } })
  }
})
</script>

<template>
  <div ref="root" class="max-w-[67rem] px-4 py-4 md:px-6 md:py-6 lg:px-10">
    <header class="flex flex-wrap items-start justify-between gap-x-3 gap-y-2">
      <div class="min-w-0 flex-1 basis-40 sm:basis-56">
        <div class="flex items-center gap-1">
          <RouterLink
            v-if="!wide && !household.suspended"
            to="/"
            aria-label="Tonight"
            class="kf-hit -ml-2.5 flex size-11 shrink-0 items-center justify-center rounded-full"
          >
            <AppIcon name="lucide:chevron-left" class="size-6" aria-hidden="true" />
          </RouterLink>
          <h1 class="font-heading text-[1.75rem] leading-tight font-bold sm:text-[2.25rem] lg:text-[2.75rem]">Account</h1>
        </div>
        <p v-if="session.account" class="[overflow-wrap:anywhere] text-ink-muted">
          <template v-if="wide">{{ session.account.displayName }}, </template>{{ session.account.email }}
        </p>
      </div>
      <div class="ml-auto flex shrink-0 sm:gap-2">
        <AppButton v-if="session.isInstanceAdmin" :variant="wide ? 'secondary' : 'quiet'" label="Admin" :icon="wide ? 'lucide:shield' : undefined" to="/admin" />
        <AppButton :variant="wide ? 'secondary' : 'quiet'" label="Sign out" :icon="wide ? 'lucide:log-out' : undefined" :loading="signingOut" @click="signOut" />
      </div>
    </header>

    <PeopleSection
      class="mt-7"
      :roster="roster"
      :expanded="expanded"
      :announcement="announcement"
      @open="show({ kind: 'person', id: $event })"
      @add="show({ kind: 'add' })"
    />

    <div class="mt-9 grid grid-cols-[repeat(auto-fit,minmax(min(100%,19rem),1fr))] gap-x-12 gap-y-9">
      <section aria-labelledby="home-heading">
        <h2 id="home-heading" class="mb-2 font-heading text-[1.375rem] font-bold">Your home</h2>
        <ul>
          <AccountRow
            row="household"
            label="Household"
            :value="householdName"
            opens="household"
            :expanded="expanded === 'household'"
            @open="show({ kind: 'household' })"
          />
          <AccountRow row="data" label="Your data" value="Download or bring in" opens="data" :expanded="expanded === 'data'" @open="show({ kind: 'data' })" />
          <AccountRow
            row="storage"
            label="Photos and files"
            :value="storageWords"
            :value-attrs="{ 'data-storage-used': '' }"
            data-storage
            :data-state="findReadState(storage, online)"
          >
            <template #info>
              <AppInfo label="About storage">
                <p>The space your household’s photos and imported files take up on the server. Recipes themselves do not count.</p>
                <p>At a limit you cannot add more photos or files until you remove some. Removing a photo frees its space at once.</p>
              </AppInfo>
            </template>
          </AccountRow>
          <AccountRow
            row="usage"
            label="AI this month"
            :value="usageWords"
            :value-attrs="{ 'data-model-usage-sentence': '' }"
            data-model-usage
            :data-state="findReadState(usage, online)"
          >
            <template #info>
              <AppInfo label="About AI this month">
                <p>Some features use an AI model, such as reading a recipe from a photo or a receipt. Each use costs the server’s owner a little, so your household has a monthly limit.</p>
                <p>At the limit those features stop until the 1st of next month. Everything else keeps working.</p>
              </AppInfo>
            </template>
          </AccountRow>
        </ul>
      </section>

      <section aria-labelledby="you-heading">
        <h2 id="you-heading" class="mb-2 font-heading text-[1.375rem] font-bold">You</h2>
        <ul>
          <AccountRow
            row="sign-in"
            label="Ways to sign in"
            :value="signInWords"
            opens="sign-in"
            :expanded="expanded === 'sign-in'"
            @open="show({ kind: 'sign-in' })"
          />
          <AccountRow row="apps" label="Connected apps" :value="appsWords" opens="apps" :expanded="expanded === 'apps'" @open="show({ kind: 'apps' })" />
          <AccountRow row="theme" label="Theme">
            <template #control><AppThemeToggle /></template>
          </AccountRow>
        </ul>
      </section>
    </div>

    <div class="mt-9 border-t border-line pt-4">
      <div class="-ml-(--kf-px) flex flex-wrap gap-x-2 gap-y-2">
        <DeleteHouseholdButton :view="current" :offline="blocked" />
        <DeleteAccountButton :offline="blocked" />
      </div>
    </div>

    <AppSidePanel v-model:open="open" :title="title" :description="description" beside :focus-after-close="findPanelOpener" :content-key="panelKey">
      <div v-if="shown" :key="panelKey" data-account-panel :data-panel="panelKey">
        <PersonPanel
          v-if="shown.kind === 'person'"
          :id="shown.id"
          :roster="roster"
          :changes="changes"
          :blocked="blocked"
          :focus-food="shown.focusFood"
          @announce="announcement = $event"
        />
        <AddPersonPanel v-else-if="shown.kind === 'add'" :roster="roster" :blocked="blocked" @added="showAdded" />
        <HouseholdPanel v-else-if="shown.kind === 'household'" :view="current" :invitations="invitations" :blocked="blocked" />
        <YourDataPanel v-else-if="shown.kind === 'data'" :archive="archive" :blocked="blocked" />
        <SignInPanel v-else-if="shown.kind === 'sign-in'" :blocked="blocked" />
        <ConnectedAppsPanel v-else :connections="connections" :tokens="tokens" :online="online" />
      </div>
      <template #foot>
        <div :ref="(element) => (footTarget = element as HTMLElement | null)" class="flex w-full flex-wrap items-center justify-end gap-2" />
      </template>
    </AppSidePanel>
  </div>
</template>
