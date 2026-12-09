<script setup lang="ts">
import AppAlert from '@/ui/AppAlert.vue'
import ImportQueueRow from './ImportQueueRow.vue'
import { useImportQueue } from './useImportQueue'

const { entries, failure, refresh } = useImportQueue()
</script>

<template>
  <section v-if="entries.length > 0 || failure" class="mt-10 sm:max-w-xl" aria-labelledby="import-queue-heading" data-import-queue>
    <h2 id="import-queue-heading" class="text-xl font-semibold">Imports in progress</h2>
    <AppAlert v-if="failure" tone="caution" title="The list could not be loaded">
      {{ failure.kind === 'unreachable' ? 'Importing needs a connection.' : failure.message }}
    </AppAlert>
    <ul v-if="entries.length > 0" class="mt-2 divide-y divide-line">
      <li v-for="entry in entries" :key="entry.item.id">
        <ImportQueueRow :item="entry.item" @discarded="refresh" />
        <ul v-if="entry.children.length > 0" class="mb-2 ml-4 divide-y divide-line border-l border-line pl-3" data-import-children>
          <li v-for="child in entry.children" :key="child.id">
            <ImportQueueRow :item="child" @discarded="refresh" />
          </li>
        </ul>
      </li>
    </ul>
  </section>
</template>
