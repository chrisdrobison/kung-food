<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { AdminOverview } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { loadAdminOverview } from '@/features/admin/adminOverviewSource'
import {
  accountsLines,
  householdsLines,
  invitesLine,
  loadFailedText,
  signUpsValue,
  spendLine,
  spendValue,
  storageCheckInfo,
  storageCheckInfoLabel,
  storageCheckLines,
  storageCheckValue,
  storageLine,
  storageValue,
} from '@/features/admin/adminOverviewText'

const overview = ref<AdminOverview | null>(null)
const failed = ref(false)

onMounted(async () => {
  try {
    overview.value = await loadAdminOverview()
  } catch {
    failed.value = true
  }
})

const tiles = computed(() => {
  const o = overview.value
  if (!o) return []
  return [
    { id: 'accounts', label: 'Accounts', value: String(o.accounts), lines: accountsLines(o), to: '/admin/accounts' },
    { id: 'households', label: 'Households', value: String(o.households), lines: householdsLines(o), to: '/admin/households' },
    { id: 'sign-ups', label: 'Sign-ups', value: signUpsValue(o), lines: [invitesLine(o.openSignUpInvites)], to: '/admin/sign-ups' },
    { id: 'spend', label: 'Model spend this month', value: spendValue(o), lines: [spendLine(o)], to: '/admin/households' },
    { id: 'storage', label: 'Storage', value: storageValue(o), lines: [storageLine] },
    { id: 'storage-check', label: 'Storage check', value: storageCheckValue(o), lines: storageCheckLines(o), info: true },
  ]
})
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">Overview</h1>
    <AppAlert v-if="failed" class="mt-3" tone="caution">{{ loadFailedText }}</AppAlert>
    <ul v-else-if="overview" class="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
      <li v-for="tile in tiles" :key="tile.id" :data-tile="tile.id" class="relative rounded-lg border border-line p-4">
        <div class="flex items-center justify-between gap-2">
          <h2 class="text-sm font-medium text-ink-muted">
            <RouterLink v-if="tile.to" :to="tile.to" class="after:absolute after:inset-0 after:content-[''] hover:underline">{{ tile.label }}</RouterLink>
            <template v-else>{{ tile.label }}</template>
          </h2>
          <AppInfo v-if="tile.info" :label="storageCheckInfoLabel" class="relative -my-2 -mr-2"><p>{{ storageCheckInfo }}</p></AppInfo>
        </div>
        <p class="mt-1 text-3xl font-semibold">{{ tile.value }}</p>
        <p v-for="line in tile.lines" :key="line" class="text-sm text-ink-muted">{{ line }}</p>
      </li>
    </ul>
  </div>
</template>
