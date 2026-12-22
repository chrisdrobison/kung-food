<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { ImportListItem } from '@/api'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu from '@/ui/AppMenu.vue'
import DiscardImport from './DiscardImport.vue'
import { getStateLabel } from './useImportQueue'

const props = defineProps<{ item: ImportListItem; nested?: boolean }>()
defineEmits<{ discarded: [] }>()

const discardable = ['NeedsChoice', 'Drafted', 'Failed']
const statusId = `import-status-${props.item.id}`
const discard = ref<InstanceType<typeof DiscardImport> | null>(null)
</script>

<template>
  <div
    :class="[
      'grid min-h-(--kf-row) grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 py-1',
      nested ? 'sm:grid-cols-[minmax(0,14.1875rem)_minmax(0,1fr)_auto]' : 'sm:grid-cols-[minmax(0,16rem)_minmax(0,1fr)_auto]',
    ]"
    data-import-item
    :data-import-id="item.id"
    :data-state="item.state"
  >
    <RouterLink
      :to="{ name: 'import', params: { importId: item.id } }"
      :aria-describedby="statusId"
      class="col-start-1 row-start-1 flex min-h-(--kf-hit) min-w-0 items-center font-medium [overflow-wrap:anywhere] underline"
      data-import-open
      >{{ item.name }}</RouterLink
    >
    <div class="col-span-2 row-start-2 min-w-0 text-ink-muted sm:col-span-1 sm:col-start-2 sm:row-start-1">
      <p :id="statusId" data-import-status>{{ getStateLabel(item.state) }}</p>
      <p v-if="item.state === 'Failed' && item.failure" class="text-sm text-ink" data-import-failure>{{ item.failure.message }}</p>
    </div>
    <div v-if="discardable.includes(item.state)" class="col-start-2 row-start-1 justify-self-end sm:col-start-3">
      <AppMenu
        :label="`More for ${item.name}`"
        :items="[{ label: 'Discard', danger: true, data: { 'data-discard': '' }, onSelect: () => discard?.ask() }]"
      >
        <template #trigger><AppIconButton icon="lucide:ellipsis" :label="`More for ${item.name}`" /></template>
      </AppMenu>
      <DiscardImport
        ref="discard"
        menu
        :import-id="item.id"
        :state="item.state"
        :kind="item.kind"
        :name="item.name"
        @discarded="$emit('discarded')"
      />
    </div>
  </div>
</template>
