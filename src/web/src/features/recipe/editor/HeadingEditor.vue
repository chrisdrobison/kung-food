<script setup lang="ts">
import { computed } from 'vue'
import AppField from '@/ui/AppField.vue'
import GutterGrip from './GutterGrip.vue'
import OpenItem from './OpenItem.vue'
import type { OpenKind, RecipeEditor } from './recipeEditor'
import { getMoveDelta } from './useEditorMoves'
import { useOpenItem } from './useOpenItem'
import type { Delta } from './moves'

const props = defineProps<{
  editor: RecipeEditor
  group: { key: string; name: string }
  kind: Extract<OpenKind, 'ingredient-heading' | 'step-heading'>
  label: string
  path: string
  error?: string
  index: number
  count: number
}>()

const emit = defineEmits<{ step: [delta: Delta]; remove: []; enter: [] }>()

const open = useOpenItem()
const sortKind = computed(() => (props.kind === 'ingredient-heading' ? 'ingredient-group' : 'step-group'))
const grip = computed(() => ({ kind: sortKind.value, label: `Move ${props.label}. Press Alt with the up or down arrow to move it.` }))

function onKeydown(event: KeyboardEvent) {
  const delta = getMoveDelta(event)
  if (delta === null) return
  event.preventDefault()
  emit('step', delta)
}
</script>

<template>
  <div :data-item="group.key" class="group/item relative" @keydown="onKeydown">
    <GutterGrip :kind="grip.kind" :label="grip.label" />
    <OpenItem
      v-if="open.isOpen(group.key)"
      :grip="grip"
      :remove-label="group.name.trim() ? `Remove heading ${group.name.trim()}` : 'Remove this heading'"
      :can-up="index > 0"
      :can-down="index < count - 1"
      @up="$emit('step', -1)"
      @down="$emit('step', 1)"
      @remove="$emit('remove')"
      @done="open.close()"
    >
      <div @focusout="editor.leave(group, 'name')">
        <AppField
          :label="`Name of ${label}`"
          hide-label
          placeholder="Heading"
          input-class="font-heading font-bold"
          :model-value="group.name"
          :name="`${path}.name`"
          :error="error"
          autocomplete="off"
          @update:model-value="editor.set(group, 'name', $event)"
          @keydown.enter.prevent="$emit('enter')"
        />
      </div>
    </OpenItem>
    <template v-else>
      <h3 class="text-lg font-bold lg:mb-1">
        <button type="button" data-row class="kf-focus-host flex min-h-11 w-full items-center text-left break-words" :aria-label="`Edit heading ${group.name.trim()}`" @click="open.openItem(kind, group.key)">
          {{ group.name }}
        </button>
      </h3>
      <p v-if="error" class="text-sm text-error" data-row-error>{{ error }}</p>
    </template>
  </div>
</template>
