<script setup lang="ts">
import { computed } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppField from '@/ui/AppField.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { sortItem } from '@/ui/sortable'
import type { IngredientGroupDraft, LineDraft, RecipeEditor } from './recipeEditor'
import { moveDelta, useEditorMoves } from './useEditorMoves'
import { unitOptions } from './unitOptions'

const props = defineProps<{
  editor: RecipeEditor
  line: LineDraft
  group: IngredientGroupDraft
  path: string
  label: string
  groupLabel: string
  placeholder: boolean
  errors: Record<string, string>
}>()

defineEmits<{ enter: []; remove: [] }>()

const moves = useEditorMoves()
const { ingredients } = moves

// The flag stays until the reviewer has named a food for the line.
const originalLabel = computed(() =>
  props.line.imported?.file ? 'From the file' : props.line.imported?.pasted ? 'As pasted' : 'As written on the page',
)
const doubtful = computed(() => props.line.imported?.doubtful === true)
const stillUnsure = computed(() => props.line.imported?.unsure === true && props.line.chips.food.trim() === '')

function keydown(event: KeyboardEvent) {
  const delta = moveDelta(event)
  if (delta === null || props.placeholder) return
  event.preventDefault()
  ingredients.stepItem(props.line, delta)
}

function paste(event: ClipboardEvent) {
  const field = event.target
  if (!(field instanceof HTMLInputElement) || !field.name.endsWith('.text')) return
  const text = event.clipboardData?.getData('text/plain') ?? ''
  if (moves.pasteIngredients(props.group, props.line, text)) event.preventDefault()
}
</script>

<template>
  <li v-bind="sortItem('ingredient', line.key)" class="space-y-3 rounded-lg border border-line bg-surface p-3" @keydown="keydown" @paste="paste">
    <div class="flex items-end gap-2">
      <AppDragHandle
        v-if="!placeholder"
        kind="ingredient"
        :aria-label="`Move ${label} of ${groupLabel}. Press Alt with the up or down arrow to move it.`"
      />
      <AppField
        class="min-w-0 flex-1"
        :label="label"
        :model-value="line.text"
        :name="`${path}.text`"
        :error="errors[`${path}.text`]"
        autocomplete="off"
        @update:model-value="editor.setLineText(line, $event)"
        @keydown.enter.prevent="$emit('enter')"
      />
    </div>
    <div v-if="line.readable" role="group" :aria-label="`Parts of ${label}`" class="grid grid-cols-2 gap-2 sm:grid-cols-4">
      <div data-chip class="rounded-lg bg-sunken p-2">
        <AppField
          compact
          label="Quantity"
          :model-value="line.chips.quantity"
          :name="`${path}.quantity`"
          :error="errors[`${path}.quantity`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'quantity', $event)"
        />
      </div>
      <div data-chip class="rounded-lg bg-sunken p-2">
        <AppSelect
          label="Unit"
          :options="unitOptions"
          :model-value="line.chips.unit"
          :name="`${path}.unit`"
          :error="errors[`${path}.unit`]"
          @update:model-value="editor.setChip(line, 'unit', $event)"
        />
      </div>
      <div data-chip class="rounded-lg bg-sunken p-2">
        <AppField
          compact
          label="Food"
          :model-value="line.chips.food"
          :name="`${path}.food`"
          :error="errors[`${path}.food`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'food', $event)"
        />
      </div>
      <div data-chip class="rounded-lg bg-sunken p-2">
        <AppField
          compact
          label="Note"
          :model-value="line.chips.note"
          :name="`${path}.note`"
          :error="errors[`${path}.note`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'note', $event)"
        />
      </div>
    </div>
    <p v-else-if="line.text.trim()" class="text-ink-muted">This line was not read as an ingredient. It is saved as typed.</p>
    <div v-if="line.imported" class="space-y-1 text-sm" data-imported-line>
      <template v-if="line.imported.suggestedByAi">
        <p data-ai-line class="flex items-start gap-2 font-medium text-ink">
          <AppIcon name="lucide:sparkles" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
          <span>Suggested by AI. Check its quantity, unit and food against the original.</span>
        </p>
        <p data-original class="text-ink-muted">{{ originalLabel }}: {{ line.imported.original }}</p>
      </template>
      <template v-else-if="stillUnsure">
        <p data-unsure class="flex items-start gap-2 font-medium text-ink">
          <AppIcon name="lucide:triangle-alert" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
          <span>Not sure about this line. Check its quantity, unit and food against the original.</span>
        </p>
        <p data-original class="text-ink-muted">{{ originalLabel }}: {{ line.imported.original }}</p>
      </template>
      <template v-else-if="doubtful">
        <p data-doubtful class="flex items-start gap-2 font-medium text-ink">
          <AppIcon name="lucide:triangle-alert" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
          <span>Check this line: the app may have read it wrongly.</span>
        </p>
        <p data-original class="text-ink-muted">{{ originalLabel }}: {{ line.imported.original }}</p>
      </template>
      <details v-else>
        <summary class="min-h-11 cursor-pointer py-2 text-ink-muted">{{ originalLabel }}</summary>
        <p data-original class="pb-2 text-ink-muted">{{ line.imported.original }}</p>
      </details>
    </div>
    <AppAlert v-if="line.replaced" tone="caution">
      You changed the text, so its parts were read again and your corrections were replaced.
    </AppAlert>
    <AppButton variant="quiet" label="Remove" :aria-label="`Remove ${label} of ${groupLabel}`" @click="$emit('remove')" />
  </li>
</template>
