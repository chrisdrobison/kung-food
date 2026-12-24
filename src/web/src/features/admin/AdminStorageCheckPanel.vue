<script setup lang="ts">
import { computed } from 'vue'
import type { AdminOverview } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { listStorageCheckFacts, notRunText, storageCheckMeaning, storageCheckMeaningLabel, storageCheckTitle } from './adminOverviewText'

const props = defineProps<{ check: AdminOverview['storageCheck'] }>()
const open = defineModel<boolean>('open', { default: false })
const facts = computed(() => listStorageCheckFacts({ storageCheck: props.check }))
</script>

<template>
  <AppSidePanel v-model:open="open" :title="storageCheckTitle" beside>
    <div data-storage-check-panel>
      <p v-if="!check" class="py-2 font-semibold">{{ notRunText }}</p>
      <dl v-else class="divide-y divide-line border-t border-line text-[0.9375rem]">
        <div v-for="fact in facts" :key="fact.label" class="flex justify-between gap-3 py-2.5">
          <dt class="text-ink-muted">{{ fact.label }}</dt>
          <dd class="text-right font-semibold">{{ fact.value }}</dd>
        </div>
      </dl>
      <div class="flex items-center gap-1 border-t border-line pt-2 text-sm text-ink-muted">
        {{ storageCheckMeaningLabel }}
        <AppInfo :label="storageCheckMeaningLabel">{{ storageCheckMeaning }}</AppInfo>
      </div>
    </div>
    <template #foot>
      <AppButton class="flex-1" label="Done" @click="open = false" />
    </template>
  </AppSidePanel>
</template>
