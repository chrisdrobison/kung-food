<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import type { ModelUsageDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import AppInfo from '@/ui/AppInfo.vue'
import { loadFailed, needsConnection, usageSentence } from './modelUsageText'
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
  <section aria-labelledby="model-usage" class="rounded-lg border border-line bg-surface p-4 sm:p-6" data-model-usage :data-state="state">
    <div class="flex items-center gap-1">
      <h2 id="model-usage" class="text-lg font-semibold">Model usage</h2>
      <AppInfo label="About model usage">
        <p>A model reads recipes for imports when the code cannot. Each household may spend up to a cap a month, in US dollars.</p>
        <p>The month is the calendar month in UTC. Imports still work without a model.</p>
      </AppInfo>
    </div>
    <p v-if="usage" class="mt-2" data-model-usage-sentence>{{ usageSentence(usage) }}</p>
    <p v-else-if="state === 'loading'" class="mt-2 text-ink-muted">Loading…</p>
    <p v-else class="mt-2 text-ink-muted" data-model-usage-sentence>{{ failed ? loadFailed : needsConnection }}</p>
  </section>
</template>
