<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { ApiProblem, type AccessTokenDetail, type MadeAccessToken } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppCheckboxGroup, { type CheckboxOption } from '@/ui/AppCheckboxGroup.vue'
import { loadTokens, makeToken, revokeToken } from './connectClaudeSource'
import { claudeCodeCommand, defaultLifetime, expiryWords, isExpired, lastUsedWords, lifetimeLabel, lifetimes as lifetimeOptions, madeWords, needsConnection, permissionLabel, permissionWords, readPermission, serverAddress, tokenPermissions } from './connectClaudeText'

const limit = 10
const online = useOnline()
const root = ref<HTMLElement | null>(null)
const tokens = ref<AccessTokenDetail[] | null>(null)
const loadFailure = ref<string | null>(null)
const name = ref('')
const chosen = ref<string[]>([readPermission])
const permissions = computed(() => chosen.value.filter((value) => value !== readPermission))
const permissionOptions: CheckboxOption[] = tokenPermissions.map((permission) => ({
  label: permission.label,
  value: permission.value,
  description: permission.allows,
  fixed: permission.value === readPermission,
  attrs: permission.hook ? { [permission.hook]: '' } : undefined,
}))
const lifetime = ref(defaultLifetime)
const nameError = ref<string | undefined>()
const revealed = ref<MadeAccessToken | null>(null)
const working = ref(false)
const problem = ref<string | null>(null)
const announcement = ref('')
const revoking = ref<AccessTokenDetail | null>(null)

const address = serverAddress(window.location.origin)
const command = computed(() => (revealed.value ? claudeCodeCommand(address, revealed.value.secret) : ''))
const full = computed(() => (tokens.value?.length ?? 0) >= limit)
const state = computed(() => (tokens.value ? 'ready' : loadFailure.value ? 'failed' : online.value ? 'loading' : 'offline'))
const revokeOpen = computed({
  get: () => revoking.value !== null,
  set: (open: boolean) => {
    if (!open) revoking.value = null
  },
})

const focus = async (selector: string) => {
  await nextTick()
  root.value?.querySelector<HTMLElement>(selector)?.focus()
}

async function load() {
  loadFailure.value = null
  try {
    tokens.value = await loadTokens()
  } catch (error) {
    loadFailure.value = failureOf(error).message
  }
}

async function run(action: () => Promise<void>) {
  if (working.value || !online.value) return
  working.value = true
  problem.value = null
  try {
    await action()
  } catch (error) {
    problem.value = failureOf(error).message
    if (error instanceof ApiProblem && (error.status === 409 || error.status === 404)) await load()
  } finally {
    working.value = false
  }
}

const make = () => {
  nameError.value = name.value.trim() ? undefined : 'Enter a name for the token.'
  if (nameError.value) return focus('[data-mcp-name]')
  return run(async () => {
    revealed.value = await makeToken(name.value.trim(), permissions.value, lifetime.value)
    name.value = ''
    await load()
    announcement.value = 'The token is made. It is shown below, once.'
    await focus('[data-mcp-token]')
  })
}

const revoke = () =>
  run(async () => {
    const token = revoking.value
    if (!token) return
    try {
      await revokeToken(token.id)
      if (revealed.value?.id === token.id) revealed.value = null
      await load()
      announcement.value = `The token ${token.name} is revoked. It no longer works.`
    } finally {
      revoking.value = null
    }
    await focus('[data-mcp-name]')
  })

async function copy(text: string, what: string, selector: string) {
  try {
    await navigator.clipboard.writeText(text)
    announcement.value = `${what} was copied.`
  } catch {
    root.value?.querySelector<HTMLInputElement>(selector)?.select?.()
    announcement.value = `${what} could not be copied. Select it and copy it yourself.`
  }
}

watch(online, (now) => now && !tokens.value && void load())
onMounted(() => online.value && void load())
</script>

<template>
  <section ref="root" aria-labelledby="connect-claude" class="rounded-lg border border-line bg-surface p-4 sm:p-6" data-mcp :data-state="state">
    <div class="flex items-center gap-1">
      <h2 id="connect-claude" class="text-lg font-semibold">Connect Claude</h2>
      <AppInfo label="About access tokens" data-mcp-about>
        <p>Give a token and the server address to Claude Code or another assistant that speaks MCP.</p>
        <ul class="list-disc space-y-1 pl-5" data-mcp-about-permissions>
          <li v-for="permission in tokenPermissions" :key="permission.value">{{ permission.label }}: {{ permission.detail }}</li>
        </ul>
        <p>What a token may do and when it stops working are chosen when it is made and cannot be changed afterwards.</p>
        <p>Keep a token as private as a password. A revoked token stops working at once.</p>
      </AppInfo>
    </div>
    <p class="text-ink-muted" data-mcp-explanation>Make a token for Claude Code or another MCP assistant.</p>
    <p class="sr-only" role="status" aria-live="polite" data-mcp-announcement>{{ announcement }}</p>

    <p v-if="state === 'offline'" class="mt-4 text-ink-muted" data-mcp-offline>{{ needsConnection }}</p>
    <p v-else-if="state === 'loading'" class="mt-4 text-ink-muted">Loading…</p>
    <div v-else-if="state === 'failed'" class="mt-4 space-y-3">
      <AppAlert tone="caution" data-mcp-load-failed>{{ loadFailure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-mcp-retry @click="load" />
    </div>

    <template v-else>
      <form class="mt-4 space-y-3" novalidate data-mcp-make @submit.prevent="make">
        <AppField
          v-model="name"
          label="Name for a new token"
          hint="Such as Claude Code on my laptop"
          autocomplete="off"
          :error="nameError"
          :disabled="full"
          :input-attrs="{ 'data-mcp-name': '', maxlength: '60' }"
        />
        <AppCheckboxGroup
          v-model="chosen"
          :label="permissionLabel"
          :options="permissionOptions"
          :disabled="full"
          data-mcp-permission
        />
        <AppSelect v-model="lifetime" :label="lifetimeLabel" :options="lifetimeOptions" :disabled="full" data-mcp-lifetime />
        <p v-if="full" class="text-ink-muted" data-mcp-full>You have {{ limit }} tokens, the most allowed. Revoke one to make another.</p>
        <AppButton type="submit" label="Make a token" :disabled="!online || full" :loading="working" data-mcp-make-button />
      </form>

      <div v-if="revealed" class="mt-6 space-y-4" data-mcp-revealed>
        <AppAlert tone="good" title="Your token is ready" data-mcp-shown-once>It is shown only now, so copy it.</AppAlert>
        <div class="space-y-2">
          <AppField label="Token" :model-value="revealed.secret" readonly autocomplete="off" :input-attrs="{ 'data-mcp-token': '' }" />
          <AppButton variant="secondary" label="Copy" aria-label="Copy the token" data-mcp-copy-token @click="copy(revealed.secret, 'The token', '[data-mcp-token]')" />
        </div>
        <div class="space-y-2">
          <AppField label="Server address" :model-value="address" readonly autocomplete="off" :input-attrs="{ 'data-mcp-address': '' }" />
          <AppButton variant="secondary" label="Copy" aria-label="Copy the server address" data-mcp-copy-address @click="copy(address, 'The server address', '[data-mcp-address]')" />
        </div>
        <div class="space-y-2">
          <h3 class="font-medium">Add it to Claude Code</h3>
          <p class="text-ink-muted">Run this in a terminal:</p>
          <pre
            tabindex="0"
            aria-label="Command that adds the server to Claude Code"
            class="rounded-md border border-line bg-sunken p-3 text-sm break-all whitespace-pre-wrap text-ink"
            data-mcp-command
            >{{ command }}</pre
          >
          <AppButton variant="secondary" label="Copy" aria-label="Copy the Claude Code command" data-mcp-copy-command @click="copy(command, 'The command', '[data-mcp-command]')" />
        </div>
      </div>

      <AppAlert tone="caution" class="mt-6" data-mcp-warning>Whoever holds a token can do what it allows, so revoke one that leaks.</AppAlert>

      <h3 class="mt-6 font-medium">Your tokens</h3>
      <p v-if="tokens!.length === 0" class="mt-2 text-ink-muted" data-mcp-none>You have no tokens.</p>
      <ul v-else class="mt-2 divide-y divide-line" data-mcp-list>
        <li v-for="token in tokens" :key="token.id" class="flex flex-wrap items-center justify-between gap-3 py-3" data-mcp-token-row :data-token-id="token.id">
          <div class="min-w-0">
            <p class="font-medium break-words" data-mcp-token-name>{{ token.name }}</p>
            <p class="text-sm text-ink-muted" data-mcp-token-permission>{{ permissionWords(token.permissions) }}</p>
            <p class="text-sm text-ink-muted" data-mcp-token-made>{{ madeWords(token.createdAt) }}</p>
            <p class="text-sm text-ink-muted" data-mcp-token-used>{{ lastUsedWords(token.lastUsedAt) }}</p>
            <p
              :class="isExpired(token.expiresAt) ? 'text-sm font-medium text-error' : 'text-sm text-ink-muted'"
              :data-expired="isExpired(token.expiresAt) ? '' : undefined"
              data-mcp-token-expiry
            >
              {{ expiryWords(token.expiresAt) }}
            </p>
          </div>
          <AppButton
            variant="secondary"
            label="Revoke"
            :aria-label="`Revoke ${token.name}`"
            :disabled="!online || working"
            data-mcp-revoke
            @click="((problem = null), (revoking = token))"
          />
        </li>
      </ul>

      <AppAlert v-if="problem" tone="caution" title="Could not change your tokens" class="mt-4" data-mcp-problem>{{ problem }}</AppAlert>
    </template>

    <AppDialog v-model:open="revokeOpen" title="Revoke this token?">
      <div class="space-y-3" data-mcp-revoke-confirm>
        <p>
          <strong>{{ revoking?.name }}</strong> stops working at once.
        </p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-mcp-revoke-cancel @click="revoking = null" />
        <AppButton variant="danger" label="Revoke" :loading="working" data-mcp-revoke-yes @click="revoke" />
      </template>
    </AppDialog>
  </section>
</template>
