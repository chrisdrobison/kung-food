<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { AdminActionEntry, AdminOverview } from '@/api'
import AdminActionList from '@/features/admin/AdminActionList.vue'
import AdminStorageCheckPanel from '@/features/admin/AdminStorageCheckPanel.vue'
import { loadAdminActivity } from '@/features/admin/adminActivitySource'
import { formatNoActivity } from '@/features/admin/adminActivityText'
import { formatDollars } from '@/features/admin/adminAmountText'
import { loadAdminOverview } from '@/features/admin/adminOverviewSource'
import {
  formatAccountsLine,
  formatCeilingLine,
  formatMoreHouseholds,
  formatOpenInvites,
  formatSignUpMode,
  formatStored,
  formatStoredLine,
  listAttention,
  loadFailedText,
  nothingText,
  storageCheckTitle,
} from '@/features/admin/adminOverviewText'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppMeter from '@/ui/AppMeter.vue'

const overview = ref<AdminOverview | null>(null)
const latest = ref<AdminActionEntry[] | null>(null)
const failed = ref(false)
const checkOpen = ref(false)

onMounted(async () => {
  try {
    overview.value = await loadAdminOverview()
  } catch {
    failed.value = true
    return
  }
  try {
    latest.value = (await loadAdminActivity('', '', 1)).entries.slice(0, 4)
  } catch {
    latest.value = null
  }
})

const attention = computed(() => (overview.value ? listAttention(overview.value) : []))
const more = computed(() => (overview.value ? formatMoreHouseholds(overview.value) : null))
const figures = computed(() => {
  const o = overview.value
  if (!o) return []
  return [
    { id: 'ai', label: 'AI this month', value: formatDollars(o.spendUsd), line: formatCeilingLine(o), to: '/admin/limits' },
    { id: 'stored', label: 'Stored', value: formatStored(o), line: formatStoredLine(o), to: '/admin/households?sort=storage' },
    { id: 'accounts', label: 'Accounts', value: String(o.accounts), line: formatAccountsLine(o), to: '/admin/accounts' },
    { id: 'sign-ups', label: 'Sign-ups', value: formatSignUpMode(o), line: formatOpenInvites(o.openSignUpInvites), to: '/admin/sign-ups' },
  ]
})

const buildActivityLink = (filter: { admin?: string; target?: string }) => ({ path: '/admin/activity', query: filter })
</script>

<template>
  <div>
    <h1 class="text-title font-semibold">Overview</h1>
    <AppAlert v-if="failed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <template v-else-if="overview">
      <section class="mt-5" aria-labelledby="admin-attention" data-attention>
        <h2 id="admin-attention" class="text-2xl">Worth a look</h2>
        <p v-if="!attention.length && !more" class="mt-2 text-ink-muted">{{ nothingText }}</p>
        <ul v-else class="mt-2 border-t border-line">
          <li v-for="item in attention" :key="item.key" class="border-b border-line" data-attention-row>
            <component
              :is="item.to ? RouterLink : 'button'"
              v-bind="item.to ? { to: item.to } : { type: 'button' }"
              class="flex min-h-(--kf-row) w-full cursor-pointer items-center gap-3 py-3 text-left hover:bg-tint"
              @click="item.to || (checkOpen = true)"
            >
              <AppIcon name="lucide:triangle-alert" class="size-5 shrink-0 text-(--kf-caution-ink)" aria-hidden="true" />
              <span class="min-w-0 flex-1">
                <span class="block font-semibold [overflow-wrap:anywhere]">{{ item.title }}</span>
                <span class="block text-[0.9375rem] text-ink-muted">{{ item.text }}</span>
              </span>
              <AppIcon name="lucide:chevron-right" class="size-5 shrink-0 text-ink-muted" aria-hidden="true" />
            </component>
          </li>
          <li v-if="more" class="border-b border-line">
            <RouterLink to="/admin/households" class="flex min-h-(--kf-row) items-center py-2 font-semibold text-primary">{{ more }}</RouterLink>
          </li>
        </ul>
      </section>

      <ul class="mt-9 grid grid-cols-2 gap-x-7 gap-y-6 xl:grid-cols-4">
        <li v-for="figure in figures" :key="figure.id" class="min-w-0" :data-figure="figure.id">
          <RouterLink :to="figure.to" class="block border-t-2 border-ink pt-3 no-underline hover:underline">
            <span class="block text-[0.9375rem] font-semibold">{{ figure.label }}</span>
            <span class="block font-heading text-[2rem] leading-tight font-bold [overflow-wrap:anywhere]">{{ figure.value }}</span>
            <AppMeter
              v-if="figure.id === 'ai' && Number(overview.modelCeilingUsd) > 0"
              class="my-1.5"
              :used="Number(overview.spendUsd)"
              :limit="Number(overview.modelCeilingUsd)"
              :use="overview.modelCeilingUse"
            />
            <span class="block text-sm text-ink-muted">{{ figure.line }}</span>
          </RouterLink>
          <AppButton v-if="figure.id === 'stored'" class="mt-2" variant="secondary" small :label="storageCheckTitle" data-storage-check @click="checkOpen = true" />
        </li>
      </ul>

      <section v-if="latest" class="mt-10" aria-labelledby="admin-latest">
        <div class="flex items-center justify-between gap-3">
          <h2 id="admin-latest" class="text-2xl">Latest changes</h2>
          <RouterLink to="/admin/activity" class="inline-flex min-h-(--kf-hit) min-w-(--kf-hit) items-center justify-end font-semibold text-primary">See all</RouterLink>
        </div>
        <AdminActionList v-if="latest.length" class="mt-2" :entries="latest" :build-link="buildActivityLink" />
        <p v-else class="mt-2 text-ink-muted">{{ formatNoActivity(false) }}</p>
      </section>
      <AdminStorageCheckPanel v-model:open="checkOpen" :check="overview.storageCheck" />
    </template>
  </div>
</template>
