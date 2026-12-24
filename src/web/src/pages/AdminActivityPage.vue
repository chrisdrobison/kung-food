<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import type { AdminActionList as AdminActions } from '@/api'
import AdminActionList from '@/features/admin/AdminActionList.vue'
import { loadAdminActivity } from '@/features/admin/adminActivitySource'
import { formatAdminChip, formatNoActivity, formatTargetChip, buildSentence, nameAdmins, loadFailedText, subtitle } from '@/features/admin/adminActivityText'
import { countPages, parsePageFromAddress, formatPagePosition } from '@/features/admin/adminAccountsText'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppIconButton from '@/ui/AppIconButton.vue'

const route = useRoute()
const readQueryParam = (name: 'admin' | 'target') => (typeof route.query[name] === 'string' ? (route.query[name] as string) : '')

const list = ref<AdminActions | null>(null)
const failed = ref(false)
let latest = 0

watch(
  [() => readQueryParam('admin'), () => readQueryParam('target'), () => parsePageFromAddress(route.query.page)],
  async ([admin, target, page]) => {
    const mine = ++latest
    failed.value = false
    try {
      const loaded = await loadAdminActivity(admin, target, page)
      if (mine === latest) list.value = loaded
    } catch {
      if (mine === latest) failed.value = true
    }
  },
  { immediate: true },
)

const pages = computed(() => (list.value ? countPages(list.value) : 1))
const page = computed(() => Number(list.value?.page ?? 1))
const buildQuery = (changes: Record<string, string | undefined>) => ({
  admin: readQueryParam('admin') || undefined,
  target: readQueryParam('target') || undefined,
  ...changes,
})
const buildPageLink = (to: number) => ({ query: buildQuery({ page: to > 1 ? String(to) : undefined }) })
const buildFilterLink = (changes: { admin?: string; target?: string }) => ({ query: buildQuery({ ...changes, page: undefined }) })

// The chips name what the filter matched: who or what an entry on the page says, else the id.
const adminLabel = computed(() => nameAdmins(list.value?.entries ?? []).get(readQueryParam('admin')) ?? readQueryParam('admin'))
const targetLabel = computed(() => {
  const match = list.value?.entries.find((e) => e.targetId === readQueryParam('target'))
  return match ? buildSentence(match).target : readQueryParam('target')
})
const filtered = computed(() => Boolean(readQueryParam('admin') || readQueryParam('target')))
</script>

<template>
  <div>
    <h1 class="text-title font-semibold">Activity</h1>
    <p class="mt-2 text-ink-muted">{{ subtitle }}</p>
    <ul v-if="filtered" class="mt-3 flex flex-wrap gap-2" aria-label="Filters">
      <li v-if="readQueryParam('admin')" class="flex items-center gap-1">
        <AppChip :label="formatAdminChip(adminLabel)" />
        <AppIconButton label="Remove admin filter" icon="lucide:x" :to="buildFilterLink({ admin: undefined })" />
      </li>
      <li v-if="readQueryParam('target')" class="flex items-center gap-1">
        <AppChip :label="formatTargetChip(targetLabel)" />
        <AppIconButton label="Remove target filter" icon="lucide:x" :to="buildFilterLink({ target: undefined })" />
      </li>
    </ul>
    <AppAlert v-if="failed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <template v-else-if="list">
      <p v-if="list.entries.length === 0" class="mt-6">{{ formatNoActivity(filtered) }}</p>
      <AdminActionList v-else class="mt-6" :entries="list.entries" :build-link="buildFilterLink" />
      <nav v-if="pages > 1" aria-label="Pages" class="mt-4 flex flex-wrap items-center gap-3">
        <AppButton label="Previous" variant="secondary" :disabled="page <= 1" :to="page > 1 ? buildPageLink(Math.min(page - 1, pages)) : undefined" />
        <span>{{ formatPagePosition(page, pages) }}</span>
        <AppButton label="Next" variant="secondary" :disabled="page >= pages" :to="page < pages ? buildPageLink(page + 1) : undefined" />
      </nav>
    </template>
  </div>
</template>
