<script setup lang="ts">
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { type DiscardTarget, useDiscardImport } from './discardImport'

const props = defineProps<DiscardTarget & { name: string; /** The row has its own menu with Discard in it; ask() opens the dialog. */ menu?: boolean }>()
const emit = defineEmits<{ discarded: [] }>()

const { open, working, problem, warning, ask, cancel, confirm } = useDiscardImport({
  importId: props.importId,
  state: props.state,
  kind: props.kind,
})

async function discard() {
  if (await confirm()) emit('discarded')
}

defineExpose({ ask })
</script>

<template>
  <AppButton v-if="!menu" variant="quiet" label="Discard" :aria-label="`Discard ${name}`" data-discard @click="ask" />
  <AppDialog v-model:open="open" title="Discard this import?">
    <div class="space-y-3">
      <p class="break-words font-medium">{{ name }}</p>
      <p data-discard-warning>{{ warning }}</p>
      <AppAlert v-if="problem">{{ problem }}</AppAlert>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="cancel" />
      <AppButton variant="danger" label="Discard import" :loading="working" data-discard-confirm @click="discard" />
    </template>
  </AppDialog>
</template>
