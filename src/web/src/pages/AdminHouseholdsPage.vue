<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { AdminHousehold, AdminHouseholdList } from '@/api'
import AdminBudgetDialog from '@/features/admin/AdminBudgetDialog.vue'
import AdminDeleteDialog from '@/features/admin/AdminDeleteDialog.vue'
import AdminStorageQuotaDialog from '@/features/admin/AdminStorageQuotaDialog.vue'
import AdminSuspendDialog from '@/features/admin/AdminSuspendDialog.vue'
import { loadAdminHouseholds, resume, type HouseholdSort } from '@/features/admin/adminHouseholdsSource'
import {
  formatCreatedDate,
  deleteLabel,
  deletingChip,
  formatHouseholdCount,
  loadFailedText,
  formatNoHouseholdsMatch,
  ownBudgetChip,
  ownStorageQuotaChip,
  formatOwners,
  resumeLabel,
  setBudgetLabel,
  setStorageQuotaLabel,
  describeHouseholdSize,
  sortLabel,
  sortOptions,
  formatSpend,
  formatStorageUse,
  suspendedChip,
  suspendLabel,
} from '@/features/admin/adminHouseholdsText'
import { countPages, parsePageFromAddress, formatPagePosition } from '@/features/admin/adminAccountsText'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppMenu from '@/ui/AppMenu.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { toFailure } from '@/features/session/useSessionStore'

const searchPause = 250

const route = useRoute()
const router = useRouter()
const readSearchFromAddress = () => (typeof route.query.search === 'string' ? route.query.search.trim() : '')
const readSortFromAddress = (): HouseholdSort => (route.query.sort === 'spend' || route.query.sort === 'storage' ? route.query.sort : 'newest')

const draft = ref(typeof route.query.search === 'string' ? route.query.search : '')
let committed = readSearchFromAddress()
let timer: ReturnType<typeof setTimeout> | undefined

function commit() {
  clearTimeout(timer)
  const next = draft.value.trim()
  if (next === committed) return
  committed = next
  void router.push({ query: { search: next || undefined, sort: route.query.sort } })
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

const sort = computed({
  get: () => readSortFromAddress(),
  set: (value: string) => void router.push({ query: { search: readSearchFromAddress() || undefined, sort: value === 'spend' || value === 'storage' ? value : undefined } }),
})

const list = ref<AdminHouseholdList | null>(null)
const failed = ref(false)
let latest = 0

async function load() {
  const mine = ++latest
  failed.value = false
  try {
    const loaded = await loadAdminHouseholds(readSearchFromAddress(), readSortFromAddress(), parsePageFromAddress(route.query.page))
    if (mine === latest) list.value = loaded
  } catch {
    if (mine === latest) failed.value = true
  }
}

watch(() => [readSearchFromAddress(), readSortFromAddress(), parsePageFromAddress(route.query.page)] as const, load, { immediate: true })

const budgeting = ref<AdminHousehold | null>(null)
const budgetingOpen = computed({
  get: () => budgeting.value !== null,
  set: (value: boolean) => {
    if (!value) budgeting.value = null
  },
})

const quotaing = ref<AdminHousehold | null>(null)
const quotaingOpen = computed({
  get: () => quotaing.value !== null,
  set: (value: boolean) => {
    if (!value) quotaing.value = null
  },
})

const suspending = ref<AdminHousehold | null>(null)
const suspendingOpen = computed({
  get: () => suspending.value !== null,
  set: (value: boolean) => {
    if (!value) suspending.value = null
  },
})

const deleting = ref<AdminHousehold | null>(null)
const deletingOpen = computed({
  get: () => deleting.value !== null,
  set: (value: boolean) => {
    if (!value) deleting.value = null
  },
})
const resumeFailure = ref<string | null>(null)
useErrorToast(resumeFailure)

async function resumeHousehold(household: AdminHousehold) {
  resumeFailure.value = null
  try {
    await resume(household.id)
  } catch (error) {
    resumeFailure.value = toFailure(error).message
    return
  }
  await load()
}

const buildHouseholdMenu = (household: AdminHousehold) => [
  { label: setBudgetLabel, onSelect: () => (budgeting.value = household) },
  { label: setStorageQuotaLabel, onSelect: () => (quotaing.value = household) },
  household.suspended
    ? { label: resumeLabel, onSelect: () => void resumeHousehold(household) }
    : { label: suspendLabel, onSelect: () => (suspending.value = household) },
  ...(household.suspended ? [{ label: deleteLabel, onSelect: () => (deleting.value = household) }] : []),
]

const pages = computed(() => (list.value ? countPages(list.value) : 1))
const page = computed(() => Number(list.value?.page ?? 1))
const shownSearch = computed(() => readSearchFromAddress())
const buildPageLink = (to: number) => ({
  query: { search: shownSearch.value || undefined, sort: readSortFromAddress() === 'newest' ? undefined : readSortFromAddress(), page: to > 1 ? String(to) : undefined },
})
</script>

<template>
  <div>
    <h1 class="text-title font-semibold">Households</h1>
    <div class="mt-3 grid gap-3 sm:grid-cols-[1fr_auto] sm:items-end">
      <AppSearchField v-model="draft" label="Search by name or email" @clear="clear" @submit="commit" />
      <AppSelect v-model="sort" :label="sortLabel" :options="sortOptions" />
    </div>
    <AppAlert v-if="failed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <template v-else-if="list">
      <p v-if="Number(list.total) === 0 && shownSearch" class="mt-3">{{ formatNoHouseholdsMatch(shownSearch) }}</p>
      <p v-else class="mt-3">{{ formatHouseholdCount(list.total) }}</p>
      <ul class="mt-3 grid gap-3">
        <li v-for="household in list.households" :key="household.id" class="rounded-lg border border-line p-4" data-household>
          <div class="flex items-start justify-between gap-2">
            <span class="flex flex-wrap items-center gap-2">
              <strong>{{ household.name }}</strong>
              <AppChip v-if="household.deleting" :label="deletingChip" tone="caution" />
              <AppChip v-else-if="household.suspended" :label="suspendedChip" tone="caution" />
            </span>
            <AppMenu v-if="!household.deleting" :label="`Actions for ${household.name}`" :items="buildHouseholdMenu(household)" />
          </div>
          <p class="break-words text-ink-muted">{{ formatOwners(household.ownerEmails) }}</p>
          <p class="mt-2">{{ describeHouseholdSize(household) }}</p>
          <p class="mt-1 flex flex-wrap items-center gap-2">
            <span>{{ formatSpend(household) }}</span>
            <AppChip v-if="household.hasOwnBudget" :label="ownBudgetChip" />
          </p>
          <p class="mt-1 flex flex-wrap items-center gap-2">
            <span data-household-storage>{{ formatStorageUse(household) }}</span>
            <AppChip v-if="household.hasOwnStorageQuota" :label="ownStorageQuotaChip" />
          </p>
          <p class="mt-1 text-sm text-ink-muted">{{ formatCreatedDate(household.createdAt) }}</p>
        </li>
      </ul>
      <nav v-if="pages > 1" aria-label="Pages" class="mt-4 flex flex-wrap items-center gap-3">
        <AppButton label="Previous" variant="secondary" :disabled="page <= 1" :to="page > 1 ? buildPageLink(Math.min(page - 1, pages)) : undefined" />
        <span>{{ formatPagePosition(page, pages) }}</span>
        <AppButton label="Next" variant="secondary" :disabled="page >= pages" :to="page < pages ? buildPageLink(page + 1) : undefined" />
      </nav>
    </template>
    <AdminSuspendDialog v-if="suspending" v-model:open="suspendingOpen" :household-id="suspending.id" :name="suspending.name" @changed="load" />
    <AdminDeleteDialog v-if="deleting" v-model:open="deletingOpen" :household="deleting" @changed="load" />
    <AdminStorageQuotaDialog
      v-if="quotaing"
      v-model:open="quotaingOpen"
      :household-id="quotaing.id"
      :name="quotaing.name"
      :quota-bytes="quotaing.storageQuotaBytes ?? null"
      :has-own-quota="quotaing.hasOwnStorageQuota"
      @changed="load"
    />
    <AdminBudgetDialog
      v-if="budgeting"
      v-model:open="budgetingOpen"
      :household-id="budgeting.id"
      :name="budgeting.name"
      :budget-usd="budgeting.budgetUsd"
      :has-own-budget="budgeting.hasOwnBudget"
      @changed="load"
    />
  </div>
</template>
