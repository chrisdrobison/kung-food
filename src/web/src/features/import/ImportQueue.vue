<script setup lang="ts">
import { computed } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import ImportQueueRow from './ImportQueueRow.vue'
import { useImportQueue } from './useImportQueue'

const props = defineProps<{ /** Whether the first row to check may have the page's filled button. */ mayFill?: boolean }>()
const emit = defineEmits<{
  choose: [importId: string]
  paste: []
  chooseAnother: []
  discarded: [importId: string]
  /** The list was asked for again after this import was discarded. */
  refreshed: [importId: string]
}>()

const { entries, failure, refresh } = useImportQueue()

const filledId = computed(() =>
  props.mayFill ? entries.value.flatMap((entry) => [entry.item, ...entry.children]).find((item) => item.state === 'Drafted')?.id : undefined,
)

async function refreshAfterDiscard(importId: string) {
  emit('discarded', importId)
  await refresh()
  emit('refreshed', importId)
}

defineExpose({ refresh })
</script>

<template>
  <section v-if="entries.length > 0 || failure" class="mt-7 lg:mt-9" aria-labelledby="import-queue-heading" data-import-queue>
    <h2 id="import-queue-heading" class="text-[1.375rem] lg:text-2xl">Not saved yet</h2>
    <AppAlert v-if="failure" class="mt-2" tone="caution" title="The list could not be loaded">
      {{ failure.kind === 'unreachable' ? 'Importing needs a connection.' : failure.message }}
    </AppAlert>
    <ul v-if="entries.length > 0" class="mt-2">
      <li v-for="entry in entries" :key="entry.item.id" class="border-t border-line">
        <ImportQueueRow
          :item="entry.item"
          :filled="entry.item.id === filledId"
          @discarded="refreshAfterDiscard(entry.item.id)"
          @choose="emit('choose', entry.item.id)"
          @paste="emit('paste')"
          @choose-another="emit('chooseAnother')"
        />
        <ul v-if="entry.children.length > 0" class="mb-2 ml-5 border-l border-line pl-4" data-import-children>
          <li v-for="child in entry.children" :key="child.id">
            <ImportQueueRow nested :item="child" :filled="child.id === filledId" @discarded="refreshAfterDiscard(child.id)" />
          </li>
        </ul>
      </li>
    </ul>
  </section>
</template>
