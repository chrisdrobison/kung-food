<script setup lang="ts">
import { computed, ref } from 'vue'
import type { OAuthConnectionDetail } from '@/api'
import { findPanelControl } from '@/features/account/findPanelControl'
import { findReadState } from '@/features/account/readingText'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { nameApp } from './connectedApps'
import { describeConnection, needsConnection } from './oauthConnectionsText'
import type { Connections } from './useConnections'

const props = defineProps<{ connections: Connections; online: boolean }>()

const ending = ref<OAuthConnectionDetail | null>(null)
const state = computed(() => findReadState(props.connections.list, props.online))
const endOpen = computed({
  get: () => ending.value !== null,
  set: (open: boolean) => {
    if (!open) ending.value = null
  },
})

let ended: string | null = null

const focusAfterEnding = () => {
  const gone = ended !== null && !props.connections.list.value?.some((connection) => connection.id === ended)
  ended = null
  return gone ? findPanelControl('[data-connection-end]:not(:disabled)', '[data-connections-copy]') : null
}

async function end() {
  const connection = ending.value
  if (!connection || !props.online) return
  ended = connection.id
  await props.connections.end(connection)
  ending.value = null
}
</script>

<template>
  <div data-connections :data-state="state">
    <p class="sr-only" role="status" aria-live="polite" data-connections-announcement>{{ connections.announcement }}</p>

    <ul v-if="connections.list.value?.length" class="divide-y divide-line border-y border-line">
      <li v-for="connection in connections.list.value" :key="connection.id" class="flex min-h-[3.375rem] items-center gap-3 py-2" data-connection :data-connection-id="connection.id">
        <span class="min-w-0 flex-1 [overflow-wrap:anywhere]">
          <span class="block font-semibold" data-connection-host>{{ nameApp(connection.clientHost) }}</span>
          <span class="block text-sm text-ink-muted" data-connection-permission>{{ describeConnection(connection.permissions, connection.householdName) }}</span>
        </span>
        <AppButton
          variant="secondary"
          small
          class="shrink-0"
          label="End"
          :aria-label="`End the connection with ${nameApp(connection.clientHost)}`"
          :disabled="!online || connections.working"
          data-connection-end
          @click="ending = connection"
        />
      </li>
    </ul>

    <p v-if="!online" class="mt-2 text-sm text-ink-muted" data-connections-offline>{{ needsConnection }}</p>
    <p v-else-if="state === 'loading'" class="text-ink-muted">Loading…</p>
    <div v-else-if="state === 'failed'" class="space-y-3">
      <AppAlert tone="caution" data-connections-load-failed>{{ connections.list.failure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-connections-retry @click="connections.list.load()" />
    </div>

    <AppDialog v-model:open="endOpen" title="End this connection?" :focus-after-close="focusAfterEnding">
      <p data-connection-end-confirm>
        <strong>{{ ending ? nameApp(ending.clientHost) : '' }}</strong> stops working at once.
      </p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="connections.working" data-connection-end-cancel @click="ending = null" />
        <AppButton variant="danger" label="End connection" :loading="connections.working" data-connection-end-yes @click="end" />
      </template>
    </AppDialog>
  </div>
</template>
