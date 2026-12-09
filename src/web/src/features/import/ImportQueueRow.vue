<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { ImportListItem } from '@/api'
import DiscardImport from './DiscardImport.vue'
import { stateLabel } from './useImportQueue'

const props = defineProps<{ item: ImportListItem }>()
defineEmits<{ discarded: [] }>()

const discardable = ['NeedsChoice', 'Drafted', 'Failed']
const statusId = `import-status-${props.item.id}`
</script>

<template>
  <div class="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 py-2" data-import-item :data-import-id="item.id" :data-state="item.state">
    <div class="min-w-0 flex-1 basis-48">
      <RouterLink
        :to="{ name: 'import', params: { importId: item.id } }"
        :aria-describedby="statusId"
        class="break-words font-medium underline"
        data-import-open
        >{{ item.name }}</RouterLink
      >
      <p :id="statusId" class="text-sm text-ink-muted" data-import-status>{{ stateLabel(item.state) }}</p>
      <p v-if="item.state === 'Failed' && item.failure" class="text-sm" data-import-failure>{{ item.failure.message }}</p>
    </div>
    <DiscardImport
      v-if="discardable.includes(item.state)"
      :import-id="item.id"
      :state="item.state"
      :kind="item.kind"
      :name="item.name"
      @discarded="$emit('discarded')"
    />
  </div>
</template>
