<script setup lang="ts">
import { ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import type { RecipeEditor } from './recipeEditor'
import { NOTES_MAX, type NoteDraft } from './recipeFacts'
import { useEditorMoves } from './useEditorMoves'
import { focusField } from './useRecipeSave'

const props = defineProps<{ editor: RecipeEditor; errors: Record<string, string> }>()

const { announce } = useEditorMoves()
const root = ref<HTMLElement | null>(null)
const name = (at: number) => `notes[${at}]`

function add() {
  props.editor.addNote()
  return focusField(root.value, name(props.editor.draft.notes.length - 1))
}

function move(note: NoteDraft, delta: -1 | 1) {
  const at = props.editor.stepNote(note, delta)
  if (at === null) return
  announce(`Note moved to place ${at + 1} of ${props.editor.draft.notes.length}`)
  return focusField(root.value, name(at))
}

function remove(note: NoteDraft, at: number) {
  props.editor.removeNote(note)
  announce('Note removed')
  const left = props.editor.draft.notes.length
  return focusField(root.value, left === 0 ? 'add-note' : name(Math.min(at, left - 1)))
}
</script>

<template>
  <section ref="root" class="space-y-3" aria-labelledby="editor-notes" data-notes-editor>
    <h2 id="editor-notes" class="text-lg font-semibold">Notes</h2>
    <p v-if="errors.notes" class="text-sm text-error" role="alert" data-notes-error>{{ errors.notes }}</p>
    <ol v-if="editor.draft.notes.length > 0" class="space-y-3">
      <li v-for="(note, at) in editor.draft.notes" :key="note.key" data-note class="space-y-2 rounded-lg border border-line bg-surface p-3">
        <AppTextarea
          :label="`Note ${at + 1}`"
          :name="name(at)"
          :model-value="note.text"
          :error="errors[name(at)]"
          @update:model-value="editor.set(note, 'text', $event)"
        />
        <div class="flex flex-wrap gap-2">
          <AppButton
            variant="quiet"
            label="Move up"
            :aria-label="`Move note ${at + 1} up`"
            :disabled="at === 0"
            @click="move(note, -1)"
          />
          <AppButton
            variant="quiet"
            label="Move down"
            :aria-label="`Move note ${at + 1} down`"
            :disabled="at === editor.draft.notes.length - 1"
            @click="move(note, 1)"
          />
          <AppButton variant="quiet" label="Remove" :aria-label="`Remove note ${at + 1}`" @click="remove(note, at)" />
        </div>
      </li>
    </ol>
    <AppButton
      variant="secondary"
      label="Add a note"
      name="add-note"
      :disabled="editor.draft.notes.length >= NOTES_MAX"
      @click="add"
    />
  </section>
</template>
