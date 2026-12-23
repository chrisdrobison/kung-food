<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { ApiProblem, type AccessTokenDetail, type CreatedAccessToken } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { toFailure } from '@/features/recipe/recipeSource'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import AccountSection from '@/features/account/AccountSection.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu from '@/ui/AppMenu.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppCheckboxGroup, { type CheckboxOption } from '@/ui/AppCheckboxGroup.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { loadTokens, makeToken, revokeToken } from './connectClaudeSource'
import { buildClaudeCodeCommand, defaultLifetime, formatExpiry, isExpired, formatLastUsed, lifetimeLabel, lifetimes as lifetimeOptions, needsConnection, permissionLabel, describePermissions, readPermission, buildServerAddress, tokenPermissions } from './connectClaudeText'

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
const revealed = ref<CreatedAccessToken | null>(null)
const making = ref(false)
const makeProblem = ref<string | null>(null)
useErrorToast(makeProblem, 'Could not make the token')
const working = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem, 'Could not change your tokens')
const announcement = ref('')
const revoking = ref<AccessTokenDetail | null>(null)
let focusToken = false
let focusMake = false

const address = buildServerAddress(window.location.origin)
const command = computed(() => (revealed.value ? buildClaudeCodeCommand(address, revealed.value.secret) : ''))
const full = computed(() => (tokens.value?.length ?? 0) >= limit)
const state = computed(() => (tokens.value ? 'ready' : loadFailure.value ? 'failed' : online.value ? 'loading' : 'offline'))
const revokeOpen = computed({
  get: () => revoking.value !== null,
  set: (open: boolean) => {
    if (!open) revoking.value = null
  },
})

async function load() {
  loadFailure.value = null
  try {
    tokens.value = await loadTokens()
  } catch (error) {
    loadFailure.value = toFailure(error).message
  }
}

async function run(action: () => Promise<void>) {
  if (working.value || !online.value) return
  working.value = true
  problem.value = null
  try {
    await action()
  } catch (error) {
    problem.value = toFailure(error).message
    if (error instanceof ApiProblem && (error.status === 409 || error.status === 404)) await load()
  } finally {
    working.value = false
  }
}

function startMaking() {
  name.value = ''
  chosen.value = [readPermission]
  lifetime.value = defaultLifetime
  nameError.value = undefined
  makeProblem.value = null
  problem.value = null
  making.value = true
}

async function make() {
  nameError.value = name.value.trim() ? undefined : 'Enter a name for the token.'
  if (nameError.value) return document.body.querySelector<HTMLElement>('[data-mcp-name]')?.focus()
  if (working.value || !online.value) return
  working.value = true
  makeProblem.value = null
  try {
    revealed.value = await makeToken(name.value.trim(), permissions.value, lifetime.value)
    focusToken = making.value
    making.value = false
    await load()
    announcement.value = 'The token is made. It is shown on the page, once.'
  } catch (error) {
    const { message } = toFailure(error)
    if (making.value) makeProblem.value = message
    else problem.value = message
    if (error instanceof ApiProblem && (error.status === 409 || error.status === 404)) await load()
  } finally {
    working.value = false
  }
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
      focusMake = true
    } finally {
      revoking.value = null
    }
  })

const focusAfterMaking = () => {
  if (!focusToken) return null
  focusToken = false
  return root.value?.querySelector<HTMLElement>('[data-mcp-token]')
}

const focusAfterRevoking = () => {
  if (!focusMake) return null
  focusMake = false
  return root.value?.querySelector<HTMLElement>('[data-mcp-make-open]')
}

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
  <AccountSection
    id="connect-claude"
    title="Connect Claude"
    info-label="About access tokens"
    :info-attrs="{ 'data-mcp-about': '' }"
    data-mcp
    :data-state="state"
  >
    <template #info>
      <p>Most people can skip this. To use Claude on the web or your phone, use Connections instead.</p>
      <p>A token is a password for a tool that asks for one, such as Claude Code. When you make it, you see what the tool can read and tick what it may change.</p>
      <p>Claude is told to ask you before it saves a recipe, plans a meal or removes an item, but the token would let it go ahead without asking.</p>
      <p>A token cannot be edited. To allow something else, make a new one and revoke the old one.</p>
    </template>
    <div ref="root">
      <p class="sr-only" role="status" aria-live="polite" data-mcp-announcement>{{ announcement }}</p>

      <p v-if="state === 'offline'" class="py-2 text-ink-muted" data-mcp-offline>{{ needsConnection }}</p>
      <p v-else-if="state === 'loading'" class="py-2 text-ink-muted">Loading…</p>
      <div v-else-if="state === 'failed'" class="space-y-3">
        <AppAlert tone="caution" data-mcp-load-failed>{{ loadFailure }}</AppAlert>
        <AppButton variant="secondary" label="Try again" data-mcp-retry @click="load" />
      </div>

      <template v-else>
        <div v-if="revealed" class="mb-3 space-y-3 rounded-lg border border-tone-good-line bg-tone-good p-3 text-tone-good-ink" data-mcp-revealed>
          <div role="status" data-mcp-shown-once>
            <p class="font-semibold">Your token is ready</p>
            <p>It is shown only now, so copy it.</p>
          </div>
          <div class="flex items-end gap-2">
            <AppField class="min-w-0 flex-1" label="Token" :model-value="revealed.secret" readonly autocomplete="off" :input-attrs="{ 'data-mcp-token': '' }" />
            <AppIconButton icon="lucide:copy" variant="secondary" full label="Copy the token" data-mcp-copy-token @click="copy(revealed.secret, 'The token', '[data-mcp-token]')" />
          </div>
          <div class="flex items-end gap-2">
            <AppField class="min-w-0 flex-1" label="Server address" :model-value="address" readonly autocomplete="off" :input-attrs="{ 'data-mcp-address': '' }" />
            <AppIconButton icon="lucide:copy" variant="secondary" full label="Copy the server address" data-mcp-copy-address @click="copy(address, 'The server address', '[data-mcp-address]')" />
          </div>
          <div class="space-y-1">
            <h3 class="text-sm font-medium">Add it to Claude Code</h3>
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

        <AccountRows data-mcp-list>
          <AccountRow v-for="token in tokens" :key="token.id" stack data-mcp-token-row :data-token-id="token.id">
            <template #name><span data-mcp-token-name>{{ token.name }}</span></template>
            <span class="block" data-mcp-token-permission>{{ describePermissions(token.permissions) }}</span>
            <span class="block text-sm">
              <span data-mcp-token-used>{{ formatLastUsed(token.lastUsedAt) }}</span>
              ·
              <span
                :class="isExpired(token.expiresAt) ? 'font-medium text-error' : ''"
                :data-expired="isExpired(token.expiresAt) ? '' : undefined"
                data-mcp-token-expiry
                >{{ formatExpiry(token.expiresAt) }}</span
              >
            </span>
            <template #action>
              <AppMenu
                :label="`More for ${token.name}`"
                :items="[{ label: 'Revoke', danger: true, data: { 'data-mcp-revoke': '' }, onSelect: () => ((problem = null), (revoking = token)) }]"
              >
                <template #trigger>
                  <AppIconButton icon="lucide:ellipsis" :label="`More for ${token.name}`" :disabled="!online || working" />
                </template>
              </AppMenu>
            </template>
          </AccountRow>
        </AccountRows>

        <AppButton
          variant="quiet"
          icon="lucide:plus"
          label="Make a token"
          :disabled="!online || full"
          :aria-describedby="full ? 'mcp-full' : undefined"
          data-mcp-make-open
          @click="startMaking"
        />
        <p v-if="full" id="mcp-full" class="mt-2 text-sm text-ink-muted" data-mcp-full>You have {{ limit }} tokens, the most allowed. Revoke one to make another.</p>
        <p class="mt-2 text-sm text-ink-muted" data-mcp-warning>Whoever holds a token can do what it allows, so revoke one that leaks.</p>

      </template>
    </div>

    <AppDialog v-model:open="making" title="Make a token" :focus-after-close="focusAfterMaking">
      <form id="mcp-make-form" class="space-y-4" novalidate data-mcp-make @submit.prevent="make">
        <AppField v-model="name" label="Name" autocomplete="off" :error="nameError" :input-attrs="{ 'data-mcp-name': '', maxlength: '60' }" />
        <AppCheckboxGroup v-model="chosen" :label="permissionLabel" :options="permissionOptions" data-mcp-permission />
        <AppSelect v-model="lifetime" :label="lifetimeLabel" :options="lifetimeOptions" data-mcp-lifetime />
      </form>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-mcp-make-cancel @click="making = false" />
        <AppButton type="submit" form="mcp-make-form" label="Make a token" :disabled="!online" :loading="working" data-mcp-make-button />
      </template>
    </AppDialog>

    <AppDialog v-model:open="revokeOpen" title="Revoke this token?" :focus-after-close="focusAfterRevoking">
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
  </AccountSection>
</template>
