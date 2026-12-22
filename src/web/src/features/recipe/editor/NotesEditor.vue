<script setup lang="ts">
import { ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppMenu from '@/ui/AppMenu.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import type { RecipeEditor } from './recipeEditor'
import { NOTES_MAX, type NoteDraft } from './recipeFacts'
import { useEditorMoves } from './useEditorMoves'
import { focusField } from './useRecipeSave'

const props = defineProps<{ editor: RecipeEditor; errors: Record<string, string> }>()

const { announce } = useEditorMoves()
const root = ref<HTMLElement | null>(null)
const buildNotePath = (at: number) => `notes[${at}]`

function add() {
  props.editor.addNote()
  return focusField(root.value, buildNotePath(props.editor.draft.notes.length - 1))
}

function move(note: NoteDraft, delta: -1 | 1) {
  const at = props.editor.stepNote(note, delta)
  if (at === null) return
  announce(`Note moved to place ${at + 1} of ${props.editor.draft.notes.length}`)
  return focusField(root.value, buildNotePath(at))
}

function remove(note: NoteDraft, at: number) {
  props.editor.removeNote(note)
  announce('Note removed')
  const left = props.editor.draft.notes.length
  return focusField(root.value, left === 0 ? 'add-note' : buildNotePath(Math.min(at, left - 1)))
}
</script>

<template>
  <section ref="root" class="space-y-2" aria-labelledby="editor-notes" data-notes-editor>
    <h2 id="editor-notes" class="text-lg font-semibold">Notes</h2>
    <p v-if="errors.notes" class="text-sm text-error" role="alert" data-notes-error>{{ errors.notes }}</p>
    <ol v-if="editor.draft.notes.length > 0" class="space-y-2">
      <li v-for="(note, at) in editor.draft.notes" :key="note.key" data-note class="flex items-start gap-1">
        <AppTextarea
          class="min-w-0 flex-1"
          :label="`Note ${at + 1}`"
          hide-label
          :rows="2"
          :name="buildNotePath(at)"
          :model-value="note.text"
          :error="errors[buildNotePath(at)]"
          @update:model-value="editor.set(note, 'text', $event)"
        />
        <AppMenu
          :label="`More for note ${at + 1}`"
          :items="[
            { label: 'Move up', icon: 'lucide:arrow-up', disabled: at === 0, onSelect: () => move(note, -1) },
            { label: 'Move down', icon: 'lucide:arrow-down', disabled: at === editor.draft.notes.length - 1, onSelect: () => move(note, 1) },
            { label: 'Remove', icon: 'lucide:trash-2', danger: true, onSelect: () => remove(note, at) },
          ]"
        />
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
