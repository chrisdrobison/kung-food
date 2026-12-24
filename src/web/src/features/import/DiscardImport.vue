<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { type DiscardTarget, useDiscardImport } from './discardImport'

const props = defineProps<DiscardTarget & { name: string; /** A bin icon, as the queue's rows have, in place of the word. */ bin?: boolean }>()
const emit = defineEmits<{ discarded: [] }>()

const { open, working, problem, discarded, warning, ask, cancel, confirm } = useDiscardImport({
  importId: props.importId,
  state: props.state,
  kind: props.kind,
})
useErrorToast(problem)

/** Tells of the discard only once the closing dialog has given focus back, so what follows can move it for good. */
function announceDiscard() {
  if (discarded.value) queueMicrotask(() => emit('discarded'))
  return null
}
</script>

<template>
  <AppIconButton v-if="bin" icon="lucide:trash-2" :label="`Discard ${name}`" class="text-ink-muted" data-discard @click="ask" />
  <AppButton v-else variant="quiet" label="Discard" :aria-label="`Discard ${name}`" data-discard @click="ask" />
  <AppDialog v-model:open="open" title="Discard this import?" :focus-after-close="announceDiscard">
    <div class="space-y-3">
      <p class="break-words font-medium">{{ name }}</p>
      <p data-discard-warning>{{ warning }}</p>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="cancel" />
      <AppButton variant="danger" label="Discard import" :loading="working" data-discard-confirm @click="confirm" />
    </template>
  </AppDialog>
</template>
