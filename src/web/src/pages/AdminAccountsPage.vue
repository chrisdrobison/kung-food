<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, useTemplateRef, watch } from 'vue'
import { useRoute } from 'vue-router'
import type { AdminAccount, AdminAccountList } from '@/api'
import AdminAccountPanel from '@/features/admin/AdminAccountPanel.vue'
import AdminAccountRow from '@/features/admin/AdminAccountRow.vue'
import { loadAdminAccounts } from '@/features/admin/adminAccountsSource'
import {
  formatAccountCount,
  formatNoAccountsMatch,
  countPages,
  loadFailedText,
  parsePageFromAddress,
  formatPagePosition,
  searchLabel,
} from '@/features/admin/adminAccountsText'
import { useOpenInAddress } from '@/features/admin/useOpenInAddress'
import { useSearchInAddress } from '@/features/admin/useSearchInAddress'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { useAppToast } from '@/ui/useAppToast'

const route = useRoute()
const { draft, commit, clear, readSearch } = useSearchInAddress()
const { openId, openPanel, closePanel } = useOpenInAddress()

const list = ref<AdminAccountList | null>(null)
const failed = ref(false)
let latest = 0
/** The search and page `list` was loaded for. */
let listFor = ''
const readWanted = () => JSON.stringify([readSearch(), parsePageFromAddress(route.query.page)])

/** Reads the list; answers false only when the read that counts failed. */
async function load() {
  const mine = ++latest
  const wanted = readWanted()
  failed.value = false
  try {
    const loaded = await loadAdminAccounts(readSearch(), parsePageFromAddress(route.query.page))
    if (mine !== latest) return true
    listFor = wanted
    list.value = loaded
  } catch {
    if (mine !== latest) return true
    failed.value = true
    return false
  }
  return true
}

watch([readSearch, () => parsePageFromAddress(route.query.page)], load, { immediate: true })

/** The account of the panel; it stays while the panel slides away. */
const shown = shallowRef<AdminAccount | null>(null)
watch(
  [openId, list],
  () => {
    if (!openId.value || !list.value) return
    const row = list.value.accounts.find((account) => account.id === openId.value)
    if (row) shown.value = row
    else if (listFor === readWanted()) closePanel()
  },
  { immediate: true },
)

onBeforeUnmount(useAppToast().takeUndo)

const panelOpen = computed({
  get: () => openId.value !== '' && shown.value?.id === openId.value,
  set: (value: boolean) => {
    if (!value) closePanel()
  },
})

const page = useTemplateRef<HTMLElement>('page')
let lastOpen = ''
watch(openId, (id) => (lastOpen = id || lastOpen), { immediate: true })
const findFocusAfterClose = () =>
  page.value?.querySelector<HTMLElement>(`[data-row="${lastOpen}"]`) ?? page.value?.querySelector<HTMLElement>('h1')

const pages = computed(() => (list.value ? countPages(list.value) : 1))
const current = computed(() => Number(list.value?.page ?? 1))
const shownSearch = computed(() => readSearch())
const buildPageLink = (to: number) => ({ query: { ...route.query, open: undefined, page: to > 1 ? String(to) : undefined } })
</script>

<template>
  <div ref="page">
    <h1 tabindex="-1" class="text-title font-semibold">Accounts</h1>
    <AppSearchField v-model="draft" class="mt-4" :label="searchLabel" :placeholder="searchLabel" hide-label @clear="clear" @submit="commit" />
    <AppAlert v-if="failed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <template v-else-if="list">
      <p v-if="Number(list.total) === 0 && shownSearch" class="mt-3 text-ink-muted">{{ formatNoAccountsMatch(shownSearch) }}</p>
      <p v-else class="mt-3 text-ink-muted">{{ formatAccountCount(list.total) }}</p>
      <ul class="mt-2 border-t border-line">
        <li v-for="account in list.accounts" :key="account.id" class="border-b border-line">
          <AdminAccountRow :account="account" :open="panelOpen && account.id === openId" @open="openPanel(account.id)" />
        </li>
      </ul>
      <nav v-if="pages > 1" aria-label="Pages" class="mt-4 flex flex-wrap items-center gap-3">
        <AppButton label="Previous" variant="secondary" :disabled="current <= 1" :to="current > 1 ? buildPageLink(Math.min(current - 1, pages)) : undefined" />
        <span>{{ formatPagePosition(current, pages) }}</span>
        <AppButton label="Next" variant="secondary" :disabled="current >= pages" :to="current < pages ? buildPageLink(current + 1) : undefined" />
      </nav>
    </template>
    <AdminAccountPanel v-if="shown" v-model:open="panelOpen" :account="shown" :reload="load" :focus-after-close="findFocusAfterClose" />
  </div>
</template>
