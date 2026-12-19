<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { AdminAccountList } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppMenu from '@/ui/AppMenu.vue'
import AdminRoleDialog from '@/features/admin/AdminRoleDialog.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { loadAdminAccounts } from '@/features/admin/adminAccountsSource'
import {
  accountCountText,
  householdsText,
  joinedText,
  lastSignInText,
  noAccountsMatchText,
  pageCount,
  pageInAddress,
  pageText,
  signInMethodsText,
} from '@/features/admin/adminAccountsText'

const searchPause = 250

const route = useRoute()
const router = useRouter()
const searchInAddress = () => (typeof route.query.search === 'string' ? route.query.search.trim() : '')

const draft = ref(typeof route.query.search === 'string' ? route.query.search : '')
let committed = searchInAddress()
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
    const next = searchInAddress()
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
  () => [searchInAddress(), pageInAddress(route.query.page)] as const,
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
const roleItems = (account: AdminAccountList['accounts'][number]) => [
  account.isInstanceAdmin
    ? { label: 'Remove admin', onSelect: () => (changing.value = { mode: 'revoke' as const, id: account.id, email: account.email }) }
    : { label: 'Make admin', onSelect: () => (changing.value = { mode: 'grant' as const, id: account.id, email: account.email }) },
]

async function reload() {
  try {
    list.value = await loadAdminAccounts(searchInAddress(), pageInAddress(route.query.page))
  } catch {
    failed.value = true
  }
}

const pages = computed(() => (list.value ? pageCount(list.value) : 1))
const page = computed(() => Number(list.value?.page ?? 1))
const shownSearch = computed(() => searchInAddress())
const pageLink = (to: number) => ({ query: { search: shownSearch.value || undefined, page: to > 1 ? String(to) : undefined } })
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">Accounts</h1>
    <AppSearchField v-model="draft" class="mt-3" label="Search by email or name" @clear="clear" @submit="commit" />
    <AppAlert v-if="failed" class="mt-3" tone="caution">Could not load the accounts. Check your connection and reload.</AppAlert>
    <template v-else-if="list">
      <p v-if="Number(list.total) === 0 && shownSearch" class="mt-3">{{ noAccountsMatchText(shownSearch) }}</p>
      <p v-else class="mt-3">{{ accountCountText(list.total) }}</p>
      <ul class="mt-3 grid gap-3">
        <li v-for="account in list.accounts" :key="account.id" class="rounded-lg border border-line p-4">
          <div class="flex items-start justify-between gap-2">
            <p class="flex flex-wrap items-center gap-2">
              <strong>{{ account.displayName }}</strong>
              <AppChip v-if="account.isInstanceAdmin" label="Admin" />
            </p>
            <AppMenu :label="`Actions for ${account.email}`" :items="roleItems(account)" />
          </div>
          <p class="break-words text-ink-muted">{{ account.email }}</p>
          <dl class="mt-3 grid gap-x-6 gap-y-2 sm:grid-cols-2">
            <div>
              <dt class="text-sm text-ink-muted">Joined</dt>
              <dd>{{ joinedText(account.createdAt) }}</dd>
            </div>
            <div>
              <dt class="text-sm text-ink-muted">Last sign-in</dt>
              <dd>{{ lastSignInText(account.lastSignInAt) }}</dd>
            </div>
            <div>
              <dt class="text-sm text-ink-muted">Signs in with</dt>
              <dd>{{ signInMethodsText(account.signInMethods) }}</dd>
            </div>
            <div>
              <dt class="text-sm text-ink-muted">Households</dt>
              <dd>{{ householdsText(account.households) }}</dd>
            </div>
          </dl>
        </li>
      </ul>
      <nav v-if="pages > 1" aria-label="Pages" class="mt-4 flex flex-wrap items-center gap-3">
        <AppButton label="Previous" variant="secondary" :disabled="page <= 1" :to="page > 1 ? pageLink(Math.min(page - 1, pages)) : undefined" />
        <span>{{ pageText(page, pages) }}</span>
        <AppButton label="Next" variant="secondary" :disabled="page >= pages" :to="page < pages ? pageLink(page + 1) : undefined" />
      </nav>
    </template>
    <AdminRoleDialog
      v-if="changing"
      v-model:open="changingOpen"
      :mode="changing.mode"
      :account-id="changing.id"
      :email="changing.email"
      @changed="reload"
    />
  </div>
</template>
