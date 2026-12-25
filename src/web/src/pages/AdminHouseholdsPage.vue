<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, useTemplateRef, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiProblem, type AdminHousehold, type AdminHouseholdList } from '@/api'
import AdminHouseholdPanel from '@/features/admin/AdminHouseholdPanel.vue'
import AdminHouseholdRow from '@/features/admin/AdminHouseholdRow.vue'
import { countPages, parsePageFromAddress, formatPagePosition } from '@/features/admin/adminAccountsText'
import { loadAdminHousehold, loadAdminHouseholds, type HouseholdSort } from '@/features/admin/adminHouseholdsSource'
import { formatHouseholdCount, formatNoHouseholdsMatch, loadFailedText, searchLabel, sortLabel, sortOptions } from '@/features/admin/adminHouseholdsText'
import { useOpenInAddress } from '@/features/admin/useOpenInAddress'
import { useSearchInAddress } from '@/features/admin/useSearchInAddress'
import { toFailure } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { useAppToast } from '@/ui/useAppToast'

const route = useRoute()
const router = useRouter()
const toast = useAppToast()
const { draft, commit, clear, readSearch } = useSearchInAddress()
const { openId, openPanel, closePanel } = useOpenInAddress()
const readSort = (): HouseholdSort => (route.query.sort === 'spend' || route.query.sort === 'storage' ? route.query.sort : 'newest')

const sort = computed({
  get: () => readSort(),
  set: (value: string) =>
    void router.push({ query: { ...route.query, sort: value === 'spend' || value === 'storage' ? value : undefined, page: undefined } }),
})

const list = ref<AdminHouseholdList | null>(null)
const failed = ref(false)
let latest = 0

async function load() {
  const mine = ++latest
  failed.value = false
  try {
    const loaded = await loadAdminHouseholds(readSearch(), readSort(), parsePageFromAddress(route.query.page))
    if (mine === latest) list.value = loaded
  } catch {
    if (mine === latest) failed.value = true
  }
}

watch([readSearch, readSort, () => parsePageFromAddress(route.query.page)], load, { immediate: true })

/** The household of the panel; it stays while the panel slides away. */
const shown = shallowRef<AdminHousehold | null>(null)

/** Puts what was just read into its row, and into the panel if that is the household it shows or is to show. */
function showReadHousehold(household: AdminHousehold) {
  if (list.value) list.value = { ...list.value, households: list.value.households.map((row) => (row.id === household.id ? household : row)) }
  if (openId.value === household.id || shown.value?.id === household.id) shown.value = household
}

/** The latest read of each household, so an older answer that comes later is dropped. */
const reads = new Map<string, number>()

/** Reads one household; answers whether it was read. */
async function readHousehold(id: string, quiet = false) {
  const mine = (reads.get(id) ?? 0) + 1
  reads.set(id, mine)
  try {
    const household = await loadAdminHousehold(id)
    if (reads.get(id) === mine) showReadHousehold(household)
    return true
  } catch (error) {
    if (openId.value !== id) return false
    if (!quiet) toast.fail(toFailure(error).message)
    const gone = error instanceof ApiProblem && error.status === 404
    if (gone || shown.value?.id !== id) closePanel()
    return false
  }
}

let asked = ''
watch(
  [openId, list, failed],
  () => {
    const id = openId.value
    if (!id) {
      asked = ''
      return
    }
    const row = list.value?.households.find((household) => household.id === id)
    if (row) {
      shown.value = row
      asked = ''
    } else if ((list.value || failed.value) && shown.value?.id !== id && asked !== id) {
      asked = id
      void readHousehold(id)
    }
  },
  { immediate: true },
)

/** Reads the list and a household again after a change; the panel says what a failed read means. */
async function refresh(householdId: string) {
  await load()
  return readHousehold(householdId, true)
}

onBeforeUnmount(toast.takeUndo)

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
    <h1 tabindex="-1" class="text-title font-semibold">Households</h1>
    <div class="mt-4 flex flex-col items-start gap-2 md:flex-row md:items-center">
      <AppSearchField v-model="draft" class="w-full flex-1" :label="searchLabel" :placeholder="searchLabel" hide-label @clear="clear" @submit="commit" />
      <AppSelect v-model="sort" class="shrink-0" :label="sortLabel" hide-label :options="sortOptions" />
    </div>
    <AppAlert v-if="failed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <template v-else-if="list">
      <p v-if="Number(list.total) === 0 && shownSearch" class="mt-3 text-ink-muted">{{ formatNoHouseholdsMatch(shownSearch) }}</p>
      <p v-else class="mt-3 text-ink-muted">{{ formatHouseholdCount(list.total) }}</p>
      <ul class="mt-2 border-t border-line">
        <li v-for="household in list.households" :key="household.id" class="border-b border-line">
          <AdminHouseholdRow :household="household" :open="panelOpen && household.id === openId" @open="openPanel(household.id)" />
        </li>
      </ul>
      <nav v-if="pages > 1" aria-label="Pages" class="mt-4 flex flex-wrap items-center gap-3">
        <AppButton label="Previous" variant="secondary" :disabled="current <= 1" :to="current > 1 ? buildPageLink(Math.min(current - 1, pages)) : undefined" />
        <span>{{ formatPagePosition(current, pages) }}</span>
        <AppButton label="Next" variant="secondary" :disabled="current >= pages" :to="current < pages ? buildPageLink(current + 1) : undefined" />
      </nav>
    </template>
    <AdminHouseholdPanel v-if="shown" v-model:open="panelOpen" :household="shown" :refresh="refresh" :focus-after-close="findFocusAfterClose" />
  </div>
</template>
