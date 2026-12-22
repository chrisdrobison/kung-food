<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppField from '@/ui/AppField.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { buildSortAttributes } from '@/ui/sortable'
import LinkRecipeDialog from './LinkRecipeDialog.vue'
import type { IngredientGroupDraft, LineDraft, RecipeEditor } from './recipeEditor'
import { getMoveDelta, useEditorMoves } from './useEditorMoves'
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
  /** Present when the line may be linked to a recipe; names the recipe being edited, which cannot be chosen. */
  linking?: { recipeId?: string }
}>()

const emit = defineEmits<{ enter: []; remove: [] }>()

const moves = useEditorMoves()
const { ingredients } = moves

// The flag stays until the reviewer has named a food for the line.
const originalLabel = computed(() =>
  props.line.imported?.file ? 'From the file' : props.line.imported?.pasted ? 'As pasted' : 'As written on the page',
)
const doubtful = computed(() => props.line.imported?.doubtful === true)
const stillUnsure = computed(() => props.line.imported?.unsure === true && props.line.chips.food.trim() === '')

// A line the reader doubted, or AI suggested, shows its parts from the start so they are checked.
const parts = ref(props.line.imported?.suggestedByAi === true || stillUnsure.value || doubtful.value)
const showing = computed(() => props.line.readable && parts.value)
const partError = computed(() => ['quantity', 'unit', 'food', 'note'].some((part) => props.errors[`${props.path}.${part}`]))
watch(partError, (failed) => failed && (parts.value = true), { immediate: true, flush: 'sync' })

const picking = ref(false)

const name = computed(() => `${props.label} of ${props.groupLabel}`)
const items = computed<MenuItem[]>(() => [
  ...(props.line.readable
    ? [{ label: parts.value ? 'Hide the parts' : 'Show the parts', icon: parts.value ? 'lucide:chevron-up' : 'lucide:chevron-down', onSelect: () => (parts.value = !parts.value) } as MenuItem]
    : []),
  ...(props.linking
    ? props.line.subRecipe
      ? [
          { label: 'Change the linked recipe', icon: 'lucide:link', onSelect: () => (picking.value = true) } as MenuItem,
          { label: 'Remove the recipe link', icon: 'lucide:unlink', onSelect: () => props.editor.setLineRecipe(props.line, null) } as MenuItem,
        ]
      : [{ label: 'Link a recipe', icon: 'lucide:link', onSelect: () => (picking.value = true) } as MenuItem]
    : []),
  { label: 'Remove', icon: 'lucide:trash-2', danger: true, onSelect: () => emit('remove') },
])

function onKeydown(event: KeyboardEvent) {
  const delta = getMoveDelta(event)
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
  <li v-bind="buildSortAttributes('ingredient', line.key)" class="space-y-2" @keydown="onKeydown" @paste="paste">
    <div class="flex items-center gap-1">
      <AppDragHandle
        v-if="!placeholder"
        kind="ingredient"
        :aria-label="`Move ${label} of ${groupLabel}. Press Alt with the up or down arrow to move it.`"
      />
      <span v-else class="min-w-(--kf-control-sm)" />
      <AppField
        class="min-w-0 flex-1"
        :label="label"
        hide-label
        :model-value="line.text"
        :name="`${path}.text`"
        :error="errors[`${path}.text`]"
        autocomplete="off"
        @update:model-value="editor.setLineText(line, $event)"
        @keydown.enter.prevent="$emit('enter')"
      />
      <AppMenu :label="`More for ${name}`" :items="items" />
    </div>
    <div v-if="showing" role="group" :aria-label="`Parts of ${label}`" class="ml-8 grid grid-cols-2 gap-2 rounded-lg bg-sunken p-2 sm:grid-cols-4" data-parts>
      <div data-chip>
        <AppField
          label="Quantity"
          :model-value="line.chips.quantity"
          :name="`${path}.quantity`"
          :error="errors[`${path}.quantity`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'quantity', $event)"
        />
      </div>
      <div data-chip>
        <AppSelect
          label="Unit"
          :options="unitOptions"
          :model-value="line.chips.unit"
          :name="`${path}.unit`"
          :error="errors[`${path}.unit`]"
          @update:model-value="editor.setChip(line, 'unit', $event)"
        />
      </div>
      <div data-chip>
        <AppField
          label="Food"
          :model-value="line.chips.food"
          :name="`${path}.food`"
          :error="errors[`${path}.food`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'food', $event)"
        />
      </div>
      <div data-chip>
        <AppField
          label="Note"
          :model-value="line.chips.note"
          :name="`${path}.note`"
          :error="errors[`${path}.note`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'note', $event)"
        />
      </div>
    </div>
    <p v-else-if="!line.readable && line.text.trim()" class="ml-8 text-sm text-ink-muted" data-saved-as-typed>Saved as typed</p>
    <p v-if="line.subRecipe" class="ml-8 text-sm text-ink-muted" data-sub-recipe>Uses the recipe {{ line.subRecipe.title }}</p>
    <p v-if="errors[`${path}.subRecipeId`]" class="ml-8 text-sm text-error" role="alert" data-sub-recipe-error>{{ errors[`${path}.subRecipeId`] }}</p>
    <div v-if="line.imported" class="ml-8 space-y-1 text-sm" data-imported-line>
      <template v-if="line.imported.suggestedByAi">
        <p data-ai-line class="flex items-start gap-2 font-medium text-ink">
          <AppIcon name="lucide:sparkles" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
          <span>Suggested by AI: check it against the original.</span>
        </p>
        <p data-original class="text-ink-muted">{{ originalLabel }}: {{ line.imported.original }}</p>
      </template>
      <template v-else-if="stillUnsure">
        <p data-unsure class="flex items-start gap-2 font-medium text-ink">
          <AppIcon name="lucide:triangle-alert" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
          <span>Not sure about this line: check it against the original.</span>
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
        <summary class="min-h-(--kf-target) cursor-pointer py-2 text-ink-muted">{{ originalLabel }}</summary>
        <p data-original class="pb-2 text-ink-muted">{{ line.imported.original }}</p>
      </details>
    </div>
    <AppAlert v-if="line.replaced" tone="caution" class="ml-8">
      The text changed, so its parts were read again.
    </AppAlert>
    <LinkRecipeDialog v-if="linking" v-model:open="picking" :exclude-id="linking.recipeId" @choose="editor.setLineRecipe(line, $event)" />
  </li>
</template>
