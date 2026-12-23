<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { AdminAccountList } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppMenu from '@/ui/AppMenu.vue'
import DeleteAccountDialog from '@/features/account/DeleteAccountDialog.vue'
import { deleteAccountLabel } from '@/features/account/accountDeletionText'
import AdminDisableDialog from '@/features/admin/AdminDisableDialog.vue'
import AdminRoleDialog from '@/features/admin/AdminRoleDialog.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { enable } from '@/features/admin/adminDisableSource'
import { disableLabel, enableLabel } from '@/features/admin/adminDisableText'
import { toFailure, useSessionStore } from '@/features/session/useSessionStore'
import { loadAdminAccounts } from '@/features/admin/adminAccountsSource'
import {
  formatAccountCount,
  formatHouseholdNames,
  formatJoinedDate,
  formatLastSignIn,
  formatNoAccountsMatch,
  countPages,
  parsePageFromAddress,
  formatPagePosition,
  formatSignInMethods,
} from '@/features/admin/adminAccountsText'

const searchPause = 250

const route = useRoute()
const session = useSessionStore()
const router = useRouter()
const readSearchFromAddress = () => (typeof route.query.search === 'string' ? route.query.search.trim() : '')

const draft = ref(typeof route.query.search === 'string' ? route.query.search : '')
let committed = readSearchFromAddress()
let timer: ReturnType<typeof setTimeout> | undefined

function commit() {
  clearTimeout(timer)
  const next = draft.value.trim()
  if (next === committed) return
  committed = next
  void router.push({ query: { search: next || undefined } })
}

function clear() {
  draft.value = ''
  commit()
}

watch(draft, () => {
  clearTimeout(timer)
  timer = setTimeout(commit, searchPause)
})

watch(
  () => route.query.search,
  () => {
    const next = readSearchFromAddress()
    if (next === committed) return
    committed = next
    clearTimeout(timer)
    draft.value = next
  },
)

onBeforeUnmount(() => clearTimeout(timer))

const list = ref<AdminAccountList | null>(null)
const failed = ref(false)
let latest = 0

watch(
  () => [readSearchFromAddress(), parsePageFromAddress(route.query.page)] as const,
  async ([search, page]) => {
    const mine = ++latest
    failed.value = false
    try {
      const loaded = await loadAdminAccounts(search, page)
      if (mine === latest) list.value = loaded
    } catch {
      if (mine === latest) failed.value = true
    }
  },
  { immediate: true },
)

const changing = ref<{ mode: 'grant' | 'revoke'; id: string; email: string } | null>(null)
const changingOpen = computed({
  get: () => changing.value !== null,
  set: (value: boolean) => {
    if (!value) changing.value = null
  },
})
const disabling = ref<{ id: string; email: string } | null>(null)
const disablingOpen = computed({
  get: () => disabling.value !== null,
  set: (value: boolean) => {
    if (!value) disabling.value = null
  },
})
const deleting = ref<{ id: string; email: string } | null>(null)
const deletingOpen = computed({
  get: () => deleting.value !== null,
  set: (value: boolean) => {
    if (!value) deleting.value = null
  },
})
const enableFailure = ref<string | null>(null)
useErrorToast(enableFailure)

async function enableAccount(account: AdminAccountList['accounts'][number]) {
  enableFailure.value = null
  try {
    await enable(account.id)
  } catch (error) {
    enableFailure.value = toFailure(error).message
    return
  }
  await reloadAccounts()
}

const buildAccountMenu = (account: AdminAccountList['accounts'][number]) => [
  account.isInstanceAdmin
    ? { label: 'Remove admin', onSelect: () => (changing.value = { mode: 'revoke' as const, id: account.id, email: account.email }) }
    : { label: 'Make admin', onSelect: () => (changing.value = { mode: 'grant' as const, id: account.id, email: account.email }) },
  ...(account.isDisabled
    ? [{ label: enableLabel, onSelect: () => void enableAccount(account) }]
    : account.id === session.account?.id
      ? []
      : [{ label: disableLabel, onSelect: () => (disabling.value = { id: account.id, email: account.email }) }]),
  { label: deleteAccountLabel, onSelect: () => (deleting.value = { id: account.id, email: account.email }) },
]

async function reloadAccounts() {
  try {
    list.value = await loadAdminAccounts(readSearchFromAddress(), parsePageFromAddress(route.query.page))
  } catch {
    failed.value = true
  }
}

const pages = computed(() => (list.value ? countPages(list.value) : 1))
const page = computed(() => Number(list.value?.page ?? 1))
const shownSearch = computed(() => readSearchFromAddress())
const buildPageLink = (to: number) => ({ query: { search: shownSearch.value || undefined, page: to > 1 ? String(to) : undefined } })
</script>

<template>
  <div>
    <h1 class="text-title font-semibold">Accounts</h1>
    <AppSearchField v-model="draft" class="mt-3" label="Search by email or name" @clear="clear" @submit="commit" />
    <AppAlert v-if="failed" class="mt-3" tone="caution">Could not load the accounts. Check your connection and reload.</AppAlert>
    <template v-else-if="list">
      <p v-if="Number(list.total) === 0 && shownSearch" class="mt-3">{{ formatNoAccountsMatch(shownSearch) }}</p>
      <p v-else class="mt-3">{{ formatAccountCount(list.total) }}</p>
      <ul class="mt-3 grid gap-3">
        <li v-for="account in list.accounts" :key="account.id" class="rounded-lg border border-line p-4">
          <div class="flex items-start justify-between gap-2">
            <p class="flex flex-wrap items-center gap-2">
              <strong>{{ account.displayName }}</strong>
              <AppChip v-if="account.isInstanceAdmin" label="Admin" />
              <AppChip v-if="account.isDisabled" label="Disabled" tone="caution" />
            </p>
            <AppMenu :label="`Actions for ${account.email}`" :items="buildAccountMenu(account)" />
          </div>
          <p class="break-words text-ink-muted">{{ account.email }}</p>
          <dl class="mt-3 grid gap-x-6 gap-y-2 sm:grid-cols-2">
            <div>
              <dt class="text-sm text-ink-muted">Joined</dt>
              <dd>{{ formatJoinedDate(account.createdAt) }}</dd>
            </div>
            <div>
              <dt class="text-sm text-ink-muted">Last sign-in</dt>
              <dd>{{ formatLastSignIn(account.lastSignInAt) }}</dd>
            </div>
            <div>
              <dt class="text-sm text-ink-muted">Signs in with</dt>
              <dd>{{ formatSignInMethods(account.signInMethods) }}</dd>
            </div>
            <div>
              <dt class="text-sm text-ink-muted">Households</dt>
              <dd>{{ formatHouseholdNames(account.households) }}</dd>
            </div>
          </dl>
        </li>
      </ul>
      <nav v-if="pages > 1" aria-label="Pages" class="mt-4 flex flex-wrap items-center gap-3">
        <AppButton label="Previous" variant="secondary" :disabled="page <= 1" :to="page > 1 ? buildPageLink(Math.min(page - 1, pages)) : undefined" />
        <span>{{ formatPagePosition(page, pages) }}</span>
        <AppButton label="Next" variant="secondary" :disabled="page >= pages" :to="page < pages ? buildPageLink(page + 1) : undefined" />
      </nav>
    </template>
    <AdminDisableDialog
      v-if="disabling"
      v-model:open="disablingOpen"
      :account-id="disabling.id"
      :email="disabling.email"
      @changed="reloadAccounts"
    />
    <DeleteAccountDialog
      v-if="deleting"
      v-model:open="deletingOpen"
      :account-id="deleting.id"
      :email="deleting.email"
      @changed="reloadAccounts"
    />
    <AdminRoleDialog
      v-if="changing"
      v-model:open="changingOpen"
      :mode="changing.mode"
      :account-id="changing.id"
      :email="changing.email"
      @changed="reloadAccounts"
    />
  </div>
</template>
