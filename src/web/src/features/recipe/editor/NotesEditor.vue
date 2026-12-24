<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import type { Delta } from './moves'
import OpenItem from './OpenItem.vue'
import type { RecipeEditor } from './recipeEditor'
import { NOTES_MAX, type NoteDraft } from './recipeFacts'
import { useEditorMoves } from './useEditorMoves'
import { useOpenItem } from './useOpenItem'

const props = defineProps<{ editor: RecipeEditor; errors: Record<string, string> }>()

const { announce } = useEditorMoves()
const open = useOpenItem()

const add = () => open.openNew('note', () => props.editor.addNote().key)

async function move(note: NoteDraft, delta: Delta) {
  const button = document.activeElement
  const at = props.editor.stepNote(note, delta)
  if (at === null) return
  announce(`Note moved to place ${at + 1} of ${props.editor.draft.notes.length}`)
  if (button instanceof HTMLElement) button.focus()
}

function remove(note: NoteDraft) {
  announce('Note removed')
  return open.remove(note.key, () => props.editor.removeNote(note))
}
</script>

<template>
  <section aria-labelledby="editor-notes" data-notes-editor data-editor-list="note">
    <h2 id="editor-notes" class="mb-2 text-[1.375rem] font-bold">Notes</h2>
    <p v-if="errors.notes" class="text-sm text-error" role="alert" data-notes-error>{{ errors.notes }}</p>
    <ol v-if="editor.draft.notes.length > 0">
      <li v-for="(note, at) in editor.draft.notes" :key="note.key" data-note :data-item="note.key" class="border-t border-line">
        <OpenItem
          v-if="open.isOpen(note.key)"
          class="my-1"
          :remove-label="`Remove note ${at + 1}`"
          :can-up="at > 0"
          :can-down="at < editor.draft.notes.length - 1"
          @up="move(note, -1)"
          @down="move(note, 1)"
          @remove="remove(note)"
          @done="open.close()"
        >
          <div @focusout="editor.leave(note, 'text')">
            <AppTextarea
              :label="`Note ${at + 1}`"
              hide-label
              autoresize
              :rows="2"
              :name="`notes[${at}]`"
              :model-value="note.text"
              :error="errors[`notes[${at}]`]"
              @update:model-value="editor.set(note, 'text', $event)"
            />
          </div>
        </OpenItem>
        <template v-else>
          <button type="button" data-row class="kf-focus-host flex min-h-11 w-full items-center py-2 text-left break-words whitespace-pre-line" :aria-label="`Edit note ${at + 1}: ${note.text.trim()}`" @click="open.openItem('note', note.key)">{{ note.text }}</button>
          <p v-if="errors[`notes[${at}]`]" class="pb-2 text-sm text-error" data-row-error>{{ errors[`notes[${at}]`] }}</p>
        </template>
      </li>
    </ol>
    <AppButton class="mt-2 -ml-(--kf-px) text-primary" variant="quiet" icon="lucide:plus" label="Add a note" name="add-note" data-add :disabled="editor.draft.notes.length >= NOTES_MAX" @click="add" />
  </section>
</template>
