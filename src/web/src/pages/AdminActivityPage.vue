<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import type { AdminActionList } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import { loadAdminActivity } from '@/features/admin/adminActivitySource'
import { describeAction, formatAdminChip, formatNoActivity, formatTargetChip, formatActionTime } from '@/features/admin/adminActivityText'
import { countPages, parsePageFromAddress, formatPagePosition } from '@/features/admin/adminAccountsText'

const route = useRoute()
const readQueryParam = (name: 'admin' | 'target') => (typeof route.query[name] === 'string' ? (route.query[name] as string) : '')

const list = ref<AdminActionList | null>(null)
const failed = ref(false)
let latest = 0

watch(
  () => [readQueryParam('admin'), readQueryParam('target'), parsePageFromAddress(route.query.page)] as const,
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
const buildFilterLink = (changes: Record<string, string | undefined>) => ({ query: buildQuery({ ...changes, page: undefined }) })

// The chips name what the filter matched: the email or name of an entry on the page, else the id.
const adminLabel = computed(() => list.value?.entries.find((e) => e.adminAccountId === readQueryParam('admin'))?.adminEmail ?? readQueryParam('admin'))
const targetLabel = computed(() => list.value?.entries.find((e) => e.targetId === readQueryParam('target'))?.targetName ?? readQueryParam('target'))
const filtered = computed(() => Boolean(readQueryParam('admin') || readQueryParam('target')))
</script>

<template>
  <div>
    <h1 class="text-title font-semibold">Activity</h1>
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
    <AppAlert v-if="failed" class="mt-3" tone="caution">Could not load the activity. Check your connection and reload.</AppAlert>
    <template v-else-if="list">
      <p v-if="list.entries.length === 0" class="mt-3">{{ formatNoActivity(filtered) }}</p>
      <div v-else class="mt-3 overflow-x-auto">
        <table class="w-full text-left">
          <thead class="text-sm text-ink-muted">
            <tr>
              <th scope="col" class="py-2 pr-4 font-normal">When</th>
              <th scope="col" class="py-2 pr-4 font-normal">Admin</th>
              <th scope="col" class="py-2 pr-4 font-normal">Action</th>
              <th scope="col" class="py-2 font-normal">Target</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="entry in list.entries" :key="entry.id" class="border-t border-line align-top">
              <td class="py-2 pr-4 whitespace-nowrap">{{ formatActionTime(entry.at) }}</td>
              <td class="py-2 pr-4 break-all">
                <RouterLink class="underline" :to="buildFilterLink({ admin: entry.adminAccountId })">{{ entry.adminEmail }}</RouterLink>
              </td>
              <td class="py-2 pr-4 whitespace-nowrap">{{ describeAction(entry.action) }}<template v-if="entry.details"> ({{ entry.details }})</template></td>
              <td class="py-2 break-all">
                <RouterLink class="underline" :to="buildFilterLink({ target: entry.targetId })">{{ entry.targetName }}</RouterLink>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <nav v-if="pages > 1" aria-label="Pages" class="mt-4 flex flex-wrap items-center gap-3">
        <AppButton label="Previous" variant="secondary" :disabled="page <= 1" :to="page > 1 ? buildPageLink(Math.min(page - 1, pages)) : undefined" />
        <span>{{ formatPagePosition(page, pages) }}</span>
        <AppButton label="Next" variant="secondary" :disabled="page >= pages" :to="page < pages ? buildPageLink(page + 1) : undefined" />
      </nav>
    </template>
  </div>
</template>
