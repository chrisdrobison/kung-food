<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import type { StorageUsedDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import AccountSection from '@/features/account/AccountSection.vue'
import { loadFailed, needsConnection, formatStorageUsed } from './storageText'
import { loadStorageUsed } from './storageSource'

const online = useOnline()
const used = ref<StorageUsedDetail | null>(null)
const failed = ref(false)

const state = computed(() => (used.value ? 'ready' : failed.value ? 'failed' : online.value ? 'loading' : 'offline'))

onMounted(async () => {
  try {
    used.value = await loadStorageUsed()
  } catch {
    failed.value = true
  }
})
</script>

<template>
  <AccountSection id="storage" title="Storage" info-label="About storage" data-storage :data-state="state">
    <template #info>
      <p>The space your household’s photos and imported files take up on the server. Recipes themselves do not count.</p>
      <p>If a limit is shown and you reach it, you cannot add more photos or files until you remove some. Removing a photo frees its space at once.</p>
    </template>
    <AccountRows>
      <AccountRow name="Photos and files">
        <span v-if="used" data-storage-used>{{ formatStorageUsed(used.bytes, used.quotaBytes) }}</span>
        <span v-else-if="state === 'loading'">Loading…</span>
        <span v-else data-storage-used>{{ failed ? loadFailed : needsConnection }}</span>
      </AccountRow>
    </AccountRows>
  </AccountSection>
</template>
