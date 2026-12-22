<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import type { ModelUsageDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import AccountRow from '@/features/account/AccountRow.vue'
import AccountRows from '@/features/account/AccountRows.vue'
import AccountSection from '@/features/account/AccountSection.vue'
import { loadFailed, needsConnection, formatUsageSentence } from './modelUsageText'
import { loadModelUsage } from './modelUsageSource'

const online = useOnline()
const usage = ref<ModelUsageDetail | null>(null)
const failed = ref(false)

const state = computed(() => (usage.value ? 'ready' : failed.value ? 'failed' : online.value ? 'loading' : 'offline'))

onMounted(async () => {
  try {
    usage.value = await loadModelUsage()
  } catch {
    failed.value = true
  }
})
</script>

<template>
  <AccountSection id="model-usage" title="Model usage" info-label="About model usage" data-model-usage :data-state="state">
    <template #info>
      <p>A model reads recipes for imports when the code cannot. Each household may spend up to a cap a month, in US dollars.</p>
      <p>The month is the calendar month in UTC. Imports still work without a model.</p>
    </template>
    <AccountRows>
      <AccountRow name="This month">
        <span v-if="usage" data-model-usage-sentence>{{ formatUsageSentence(usage) }}</span>
        <span v-else-if="state === 'loading'">Loading…</span>
        <span v-else data-model-usage-sentence>{{ failed ? loadFailed : needsConnection }}</span>
      </AccountRow>
    </AccountRows>
  </AccountSection>
</template>
