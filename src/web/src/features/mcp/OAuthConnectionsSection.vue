<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { ApiProblem, type OAuthConnectionDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { needsConnection } from './connectClaudeText'
import { endConnection, loadConnections } from './oauthConnectionsSource'
import {
  aboutConnections,
  allowedWords,
  callsItselfWords,
  connectionsExplanation,
  connectionsTitle,
  grantWords,
  householdWords,
  noConnections,
  serverAddress,
  signInSentence,
  signInTitle,
} from './oauthConnectionsText'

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
  <section aria-labelledby="oauth-connections" class="rounded-lg border border-line bg-surface p-4 sm:p-6" data-connections :data-state="state">
    <div class="flex items-center gap-1">
      <h2 id="oauth-connections" class="text-lg font-semibold">{{ connectionsTitle }}</h2>
      <AppInfo label="About connections" data-connections-about>
        <p v-for="line in aboutConnections" :key="line">{{ line }}</p>
      </AppInfo>
    </div>
    <p class="text-ink-muted" data-connections-explanation>{{ connectionsExplanation }}</p>
    <p class="sr-only" role="status" aria-live="polite" data-connections-announcement>{{ announcement }}</p>

    <div class="mt-4 space-y-2" data-connections-sign-in>
      <h3 class="font-medium">{{ signInTitle }}</h3>
      <p class="text-ink-muted">{{ signInSentence }}</p>
      <AppField label="Connector address" :model-value="address" readonly autocomplete="off" :input-attrs="{ 'data-connections-address': '' }" />
      <AppButton variant="secondary" label="Copy" aria-label="Copy the connector address" data-connections-copy @click="copyAddress" />
    </div>

    <p v-if="state === 'offline'" class="mt-4 text-ink-muted" data-connections-offline>{{ needsConnection }}</p>
    <p v-else-if="state === 'loading'" class="mt-4 text-ink-muted">Loading…</p>
    <div v-else-if="state === 'failed'" class="mt-4 space-y-3">
      <AppAlert tone="caution" data-connections-load-failed>{{ loadFailure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-connections-retry @click="load" />
    </div>

    <template v-else>
      <p v-if="connections!.length === 0" class="mt-4 text-ink-muted" data-connections-none>{{ noConnections }}</p>
      <ul v-else class="mt-4 divide-y divide-line" data-connections-list>
        <li v-for="connection in connections" :key="connection.id" class="flex flex-wrap items-center justify-between gap-3 py-3" data-connection :data-connection-id="connection.id">
          <div class="min-w-0">
            <p class="font-medium break-words" data-connection-host>{{ connection.clientHost }}</p>
            <p class="text-sm text-ink-muted break-words" data-connection-name>{{ callsItselfWords(connection.clientName) }}</p>
            <p class="text-sm text-ink-muted" data-connection-household>{{ householdWords(connection.householdName) }}</p>
            <p class="text-sm text-ink-muted" data-connection-permission>{{ grantWords(connection.permissions) }}</p>
            <p class="text-sm text-ink-muted" data-connection-allowed>{{ allowedWords(connection.createdAt) }}</p>
          </div>
          <AppButton
            variant="secondary"
            label="End connection"
            :aria-label="`End the connection with ${connection.clientHost}`"
            :disabled="!online || working"
            data-connection-end
            @click="((problem = null), (ending = connection))"
          />
        </li>
      </ul>
      <AppAlert v-if="problem" tone="caution" title="Could not end the connection" class="mt-4" data-connections-problem>{{ problem }}</AppAlert>
    </template>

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
  </section>
</template>
