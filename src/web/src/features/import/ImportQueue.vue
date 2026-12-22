<script setup lang="ts">
import { nextTick } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import ImportQueueRow from './ImportQueueRow.vue'
import { useImportQueue } from './useImportQueue'

const { entries, failure, refresh } = useImportQueue()

defineExpose({ refresh })

/** Focuses the page heading, since the discarded row took its menu button. */
async function focusHeadingAfterDiscard() {
  await refresh()
  await nextTick()
  document.querySelector<HTMLElement>('[data-page-heading]')?.focus()
}
</script>

<template>
  <section v-if="entries.length > 0 || failure" class="mt-8 max-w-3xl" aria-labelledby="import-queue-heading" data-import-queue>
    <h2 id="import-queue-heading" class="text-base font-semibold">Imports in progress</h2>
    <AppAlert v-if="failure" tone="caution" title="The list could not be loaded">
      {{ failure.kind === 'unreachable' ? 'Importing needs a connection.' : failure.message }}
    </AppAlert>
    <ul v-if="entries.length > 0" class="mt-2 divide-y divide-line">
      <li v-for="entry in entries" :key="entry.item.id">
        <ImportQueueRow :item="entry.item" @discarded="focusHeadingAfterDiscard" />
        <ul v-if="entry.children.length > 0" class="mb-1 ml-4 divide-y divide-line border-l border-line pl-3" data-import-children>
          <li v-for="child in entry.children" :key="child.id">
            <ImportQueueRow nested :item="child" @discarded="focusHeadingAfterDiscard" />
          </li>
        </ul>
      </li>
    </ul>
  </section>
</template>
