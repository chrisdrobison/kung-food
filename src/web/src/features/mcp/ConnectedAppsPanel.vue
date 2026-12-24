<script setup lang="ts">
import { computed, nextTick, ref, useTemplateRef, watch } from 'vue'
import PanelFoot from '@/features/account/PanelFoot.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AccessTokenList from './AccessTokenList.vue'
import ConnectedAppList from './ConnectedAppList.vue'
import { buildServerAddress } from './connectClaudeText'
import MakeTokenForm from './MakeTokenForm.vue'
import { aboutConnections, connectSteps } from './oauthConnectionsText'
import type { AccessTokens } from './useAccessTokens'
import type { Connections } from './useConnections'

const props = defineProps<{ connections: Connections; tokens: AccessTokens; online: boolean }>()

const root = useTemplateRef<HTMLElement>('root')
const list = useTemplateRef('list')
const address = buildServerAddress(window.location.origin)
const copied = ref('')
const making = ref(false)
const wanted = ref<boolean | null>(null)

const showTokens = computed(
  () => wanted.value ?? (!!props.tokens.revealed || !!props.tokens.list.failure || (props.tokens.list.value?.length ?? 0) > 0),
)

// Revoking the last token must not fold the tokens away.
watch(showTokens, (show) => show && (wanted.value ??= true), { immediate: true })

async function copyAddress() {
  try {
    await navigator.clipboard.writeText(address)
    copied.value = 'The connector address was copied.'
  } catch {
    root.value?.querySelector<HTMLInputElement>('[data-connections-address]')?.select?.()
    copied.value = 'The connector address could not be copied. Select it and copy it yourself.'
  }
}

async function finishMaking() {
  making.value = false
  await nextTick()
  await list.value?.focusToken()
}

async function cancelMaking() {
  making.value = false
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-mcp-make-open]')?.focus()
}
</script>

<template>
  <div ref="root">
    <MakeTokenForm v-if="making" :tokens="tokens" :online="online" @made="finishMaking" @cancel="cancelMaking" />
    <div v-else class="space-y-5">
      <ConnectedAppList :connections="connections" :online="online" />

      <div class="space-y-3">
        <div class="flex items-center gap-1">
          <h3 class="text-[1.0625rem] font-bold">Connect Claude or ChatGPT</h3>
          <AppInfo label="About connected apps" data-connections-about>
            <p v-for="line in aboutConnections" :key="line">{{ line }}</p>
          </AppInfo>
        </div>
        <ol class="list-decimal space-y-1 pl-5">
          <li v-for="step in connectSteps" :key="step">{{ step }}</li>
        </ol>
        <div class="flex items-end gap-2">
          <AppField class="min-w-0 flex-1" label="Address" :model-value="address" readonly autocomplete="off" :input-attrs="{ 'data-connections-address': '' }" />
          <AppButton variant="secondary" label="Copy" aria-label="Copy the connector address" data-connections-copy @click="copyAddress" />
        </div>
        <p class="sr-only" role="status" aria-live="polite">{{ copied }}</p>
      </div>

      <div class="space-y-3 border-t border-line pt-3">
        <AppButton variant="quiet" class="-ml-(--kf-px) text-(--kf-link)" label="Use a token instead" :aria-expanded="showTokens" data-mcp-token-open @click="wanted = !showTokens" />
        <AccessTokenList v-if="showTokens" ref="list" :tokens="tokens" :online="online" @make="making = true" />
      </div>
      <PanelFoot />
    </div>
  </div>
</template>
