<script setup lang="ts">
import { useRouter } from 'vue-router'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { leaveListNotice } from '../listNotice'
import { useUndoImport } from './useUndoImport'

const props = defineProps<{ importId: string; recipeId: string; title: string; edits: number; pasted?: boolean; offline?: boolean }>()

const router = useRouter()
const { open, working, problem, warning, confirmLabel, ask, cancel, confirm } = useUndoImport({
  importId: props.importId,
  recipeId: props.recipeId,
  edits: props.edits,
  pasted: props.pasted,
})

async function undo() {
  if (!(await confirm())) return
  leaveListNotice(`The import was undone. “${props.title}” and ${props.pasted ? 'the pasted text' : 'the saved copy of the page'} were removed.`)
  await router.replace({ name: 'recipes' })
}
</script>

<template>
  <span class="inline-flex flex-col items-start">
    <AppButton variant="quiet" label="Undo import" :disabled="offline" :aria-describedby="offline ? 'undo-import-offline' : undefined" @click="ask" />
    <span v-if="offline" id="undo-import-offline" class="text-sm text-ink-muted">Undoing an import needs a connection.</span>
  </span>
  <AppDialog v-model:open="open" title="Undo this import?">
    <div class="space-y-3">
      <p data-undo-warning>{{ warning }}</p>
      <AppAlert v-if="problem">{{ problem }}</AppAlert>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="cancel" />
      <AppButton variant="danger" :label="confirmLabel" :loading="working" @click="undo" />
    </template>
  </AppDialog>
</template>
