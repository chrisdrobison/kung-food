<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { ApiProblem, type OAuthConnectionDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import AccountSection from '@/features/account/AccountSection.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu from '@/ui/AppMenu.vue'
import { needsConnection } from './connectClaudeText'
import { endConnection, loadConnections } from './oauthConnectionsSource'
import { aboutConnections, connectionWords, connectionsTitle, serverAddress, signInSentence } from './oauthConnectionsText'

const online = useOnline()
const connections = ref<OAuthConnectionDetail[] | null>(null)
const loadFailure = ref<string | null>(null)
const working = ref(false)
const problem = ref<string | null>(null)
const announcement = ref('')
const ending = ref<OAuthConnectionDetail | null>(null)
const address = serverAddress(window.location.origin)

const state = computed(() => (connections.value ? 'ready' : loadFailure.value ? 'failed' : online.value ? 'loading' : 'offline'))
const endOpen = computed({
  get: () => ending.value !== null,
  set: (open: boolean) => {
    if (!open) ending.value = null
  },
})

async function load() {
  loadFailure.value = null
  try {
    connections.value = await loadConnections()
  } catch (error) {
    loadFailure.value = failureOf(error).message
  }
}

async function end() {
  const connection = ending.value
  if (!connection || working.value || !online.value) return
  working.value = true
  problem.value = null
  try {
    await endConnection(connection.id)
    await load()
    announcement.value = `The connection with ${connection.clientHost} is ended. It no longer works.`
  } catch (error) {
    problem.value = failureOf(error).message
    if (error instanceof ApiProblem && error.status === 404) await load()
  } finally {
    working.value = false
    ending.value = null
  }
}

async function copyAddress() {
  try {
    await navigator.clipboard.writeText(address)
    announcement.value = 'The connector address was copied.'
  } catch {
    announcement.value = 'The connector address could not be copied. Select it and copy it yourself.'
  }
}

watch(online, (now) => now && !connections.value && void load())
onMounted(() => online.value && void load())
</script>

<template>
  <AccountSection
    id="oauth-connections"
    :title="connectionsTitle"
    info-label="About connections"
    :info-attrs="{ 'data-connections-about': '' }"
    data-connections
    :data-state="state"
  >
    <template #info>
      <p v-for="line in aboutConnections" :key="line">{{ line }}</p>
      <p>{{ signInSentence }}</p>
    </template>
    <p class="sr-only" role="status" aria-live="polite" data-connections-announcement>{{ announcement }}</p>

    <AccountRows>
      <AccountRow name="Connector address" stack data-connections-sign-in>
        <code class="text-sm break-all" data-connections-address>{{ address }}</code>
        <template #action>
          <AppIconButton icon="lucide:copy" label="Copy the connector address" data-connections-copy @click="copyAddress" />
        </template>
      </AccountRow>

      <AccountRow
        v-for="connection in state === 'ready' ? connections : []"
        :key="connection.id"
        stack
        data-connection
        :data-connection-id="connection.id"
      >
        <template #name><span data-connection-host>{{ connection.clientHost }}</span></template>
        <span data-connection-permission>{{ connectionWords(connection.permissions, connection.householdName) }}</span>
        <template #action>
          <AppMenu
            :label="`More for ${connection.clientHost}`"
            :items="[{ label: 'End connection', danger: true, data: { 'data-connection-end': '' }, onSelect: () => ((problem = null), (ending = connection)) }]"
          >
            <template #trigger>
              <AppIconButton icon="lucide:ellipsis" :label="`More for ${connection.clientHost}`" :disabled="!online || working" />
            </template>
          </AppMenu>
        </template>
      </AccountRow>
    </AccountRows>

    <p v-if="state === 'offline'" class="mt-2 text-sm text-ink-muted" data-connections-offline>{{ needsConnection }}</p>
    <p v-else-if="state === 'loading'" class="mt-2 text-ink-muted">Loading…</p>
    <div v-else-if="state === 'failed'" class="mt-2 space-y-3">
      <AppAlert tone="caution" data-connections-load-failed>{{ loadFailure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-connections-retry @click="load" />
    </div>
    <AppAlert v-else-if="problem" tone="caution" title="Could not end the connection" class="mt-3" data-connections-problem>{{ problem }}</AppAlert>

    <AppDialog v-model:open="endOpen" title="End this connection?">
      <div class="space-y-3" data-connection-end-confirm>
        <p>
          <strong>{{ ending?.clientHost }}</strong> stops working at once.
        </p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-connection-end-cancel @click="ending = null" />
        <AppButton variant="danger" label="End connection" :loading="working" data-connection-end-yes @click="end" />
      </template>
    </AppDialog>
  </AccountSection>
</template>
