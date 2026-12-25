<script setup lang="ts">
import { computed, nextTick, ref, useTemplateRef } from 'vue'
import type { AccessTokenDetail } from '@/api'
import { findReadState } from '@/features/account/readingText'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppInfo from '@/ui/AppInfo.vue'
import {
  buildClaudeCodeCommand,
  buildServerAddress,
  describePermissions,
  formatExpiry,
  formatLastUsed,
  isExpired,
  needsConnection,
} from './connectClaudeText'
import type { AccessTokens } from './useAccessTokens'

const limit = 10

const props = defineProps<{ tokens: AccessTokens; online: boolean }>()

const emit = defineEmits<{ make: [] }>()

const root = useTemplateRef<HTMLElement>('root')
const address = buildServerAddress(window.location.origin)
const command = computed(() => (props.tokens.revealed ? buildClaudeCodeCommand(address, props.tokens.revealed.secret) : ''))
const state = computed(() => findReadState(props.tokens.list, props.online))
const full = computed(() => (props.tokens.list.value?.length ?? 0) >= limit)
const revoking = ref<AccessTokenDetail | null>(null)
let focusMake = false
const revokeOpen = computed({
  get: () => revoking.value !== null,
  set: (open: boolean) => {
    if (!open) revoking.value = null
  },
})

async function revoke() {
  const token = revoking.value
  if (!token || !props.online) return
  focusMake = await props.tokens.revoke(token)
  revoking.value = null
}

const focusAfterRevoking = () => {
  if (!focusMake) return null
  focusMake = false
  return root.value?.querySelector<HTMLElement>('[data-mcp-make-open]')
}

async function copy(text: string, what: string, selector: string) {
  try {
    await navigator.clipboard.writeText(text)
    props.tokens.announce(`${what} was copied.`)
  } catch {
    root.value?.querySelector<HTMLInputElement>(selector)?.select?.()
    props.tokens.announce(`${what} could not be copied. Select it and copy it yourself.`)
  }
}

/** Shows the token just made, once the form has given way to the list. */
async function focusToken() {
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-mcp-token]')?.focus()
}

defineExpose({ focusToken })
</script>

<template>
  <div ref="root" data-mcp :data-state="state">
    <div class="mb-2 flex items-center gap-1">
      <h3 class="text-[1.0625rem] font-bold">Tokens</h3>
      <AppInfo label="About access tokens" data-mcp-about>
        <p>Most people can skip this. To use Claude on the web or your phone, connect it above instead.</p>
        <p>A token is a password for a tool that asks for one, such as Claude Code. When you make it, you tick what it may change.</p>
        <p>Claude is told to ask you before it saves a recipe, plans a meal or removes an item, but the token would let it go ahead without asking.</p>
        <p>A token cannot be edited. To allow something else, make a new one and revoke the old one.</p>
      </AppInfo>
    </div>
    <p class="sr-only" role="status" aria-live="polite" data-mcp-announcement>{{ tokens.announcement }}</p>

    <p v-if="!online" class="py-2 text-ink-muted" data-mcp-offline>{{ needsConnection }}</p>
    <p v-else-if="state === 'loading'" class="py-2 text-ink-muted">Loading…</p>
    <div v-else-if="state === 'failed'" class="space-y-3">
      <AppAlert tone="caution" data-mcp-load-failed>{{ tokens.list.failure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-mcp-retry @click="tokens.list.load()" />
    </div>

    <template v-if="tokens.revealed || state === 'ready'">
      <div v-if="tokens.revealed" class="mb-3 space-y-3 rounded-lg border border-tone-good-line bg-tone-good p-3 text-tone-good-ink" data-mcp-revealed>
        <div role="status" data-mcp-shown-once>
          <p class="font-semibold">Your token is ready</p>
          <p>It is kept until you leave this page, so copy it.</p>
        </div>
        <div class="flex items-end gap-2">
          <AppField class="min-w-0 flex-1" label="Token" :model-value="tokens.revealed.secret" readonly autocomplete="off" :input-attrs="{ 'data-mcp-token': '' }" />
          <AppIconButton icon="lucide:copy" variant="secondary" full label="Copy the token" data-mcp-copy-token @click="copy(tokens.revealed!.secret, 'The token', '[data-mcp-token]')" />
        </div>
        <div class="flex items-end gap-2">
          <AppField class="min-w-0 flex-1" label="Server address" :model-value="address" readonly autocomplete="off" :input-attrs="{ 'data-mcp-address': '' }" />
          <AppIconButton icon="lucide:copy" variant="secondary" full label="Copy the server address" data-mcp-copy-address @click="copy(address, 'The server address', '[data-mcp-address]')" />
        </div>
        <div class="space-y-1">
          <h4 class="text-sm font-medium">Add it to Claude Code</h4>
          <div class="flex items-start gap-2">
            <pre
              tabindex="0"
              aria-label="Command that adds the server to Claude Code"
              class="min-w-0 flex-1 rounded-md border border-line bg-surface p-3 text-sm break-all whitespace-pre-wrap text-ink"
              data-mcp-command
              >{{ command }}</pre
            >
            <AppIconButton icon="lucide:copy" variant="secondary" full label="Copy the Claude Code command" data-mcp-copy-command @click="copy(command, 'The command', '[data-mcp-command]')" />
          </div>
        </div>
      </div>

      <ul v-if="tokens.list.value?.length" class="divide-y divide-line border-y border-line" data-mcp-list>
        <li v-for="token in tokens.list.value" :key="token.id" class="flex items-center gap-3 py-2" data-mcp-token-row :data-token-id="token.id">
          <span class="min-w-0 flex-1 [overflow-wrap:anywhere]">
            <span class="block font-semibold" data-mcp-token-name>{{ token.name }}</span>
            <span class="block text-sm text-ink-muted" data-mcp-token-permission>{{ describePermissions(token.permissions) }}</span>
            <span class="block text-sm text-ink-muted">
              <span data-mcp-token-used>{{ formatLastUsed(token.lastUsedAt) }}</span>
              ·
              <span
                :class="isExpired(token.expiresAt) ? 'font-medium text-error' : ''"
                :data-expired="isExpired(token.expiresAt) ? '' : undefined"
                data-mcp-token-expiry
                >{{ formatExpiry(token.expiresAt) }}</span
              >
            </span>
          </span>
          <AppButton
            variant="quiet"
            small
            class="shrink-0 text-tone-bad-ink"
            label="Revoke"
            :aria-label="`Revoke ${token.name}`"
            :disabled="!online || tokens.working"
            data-mcp-revoke
            @click="revoking = token"
          />
        </li>
      </ul>

      <template v-if="state === 'ready'">
        <AppButton
          class="mt-2"
          variant="secondary"
          icon="lucide:plus"
          label="Make a token"
          :disabled="!online || full"
          :aria-describedby="full ? 'mcp-full' : undefined"
          data-mcp-make-open
          @click="emit('make')"
        />
        <p v-if="full" id="mcp-full" class="mt-2 text-sm text-ink-muted" data-mcp-full>You have {{ limit }} tokens, the most allowed. Revoke one to make another.</p>
        <p class="mt-2 text-sm text-ink-muted" data-mcp-warning>Whoever holds a token can do what it allows, so revoke one that leaks.</p>
      </template>
    </template>

    <AppDialog v-model:open="revokeOpen" title="Revoke this token?" :focus-after-close="focusAfterRevoking">
      <p data-mcp-revoke-confirm>
        <strong>{{ revoking?.name }}</strong> stops working at once.
      </p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="tokens.working" data-mcp-revoke-cancel @click="revoking = null" />
        <AppButton variant="danger" label="Revoke" :loading="tokens.working" data-mcp-revoke-yes @click="revoke" />
      </template>
    </AppDialog>
  </div>
</template>
