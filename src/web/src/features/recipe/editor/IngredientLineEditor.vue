<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import type { MenuItem } from '@/ui/AppMenu.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { buildSortAttributes } from '@/ui/sortable'
import { describeLine, formatShownLine } from './describeLine'
import GutterGrip from './GutterGrip.vue'
import LinkRecipeDialog from './LinkRecipeDialog.vue'
import type { Delta } from './moves'
import OpenItem from './OpenItem.vue'
import { needsCheck, type IngredientGroupDraft, type LineDraft, type RecipeEditor } from './recipeEditor'
import { unitOptions } from './unitOptions'
import { getMoveDelta, useEditorMoves } from './useEditorMoves'
import { useOpenItem } from './useOpenItem'

const props = defineProps<{
  editor: RecipeEditor
  line: LineDraft
  group: IngredientGroupDraft
  path: string
  label: string
  groupLabel: string
  canUp: boolean
  canDown: boolean
  /** Whether a heading can be put above this line. */
  splittable: boolean
  errors: Record<string, string>
  /** Present when the line may be linked to a recipe; names the recipe being edited, which cannot be chosen. */
  linking?: { recipeId?: string }
}>()

defineEmits<{ enter: [] }>()

const moves = useEditorMoves()
const { ingredients } = moves
const open = useOpenItem()

const isOpen = computed(() => open.isOpen(props.line.key))
const shown = computed(() => describeLine(props.line))
const words = computed(() => formatShownLine(props.line))
const blank = computed(() => props.line.text.trim() === '')
const checking = computed(() => needsCheck(props.line))
const doubt = computed(() => (props.line.imported?.suggestedByAi ? 'ai' : props.line.imported?.unsure ? 'unsure' : 'doubtful'))
const source = computed(() => (props.line.imported?.file ? 'File' : props.line.imported?.pasted ? 'Text' : 'Page'))

const partNames = ['quantity', 'unit', 'food', 'note'] as const
const partError = computed(() => partNames.some((part) => props.errors[`${props.path}.${part}`]))
const rowErrors = computed(() => Object.entries(props.errors).filter(([name]) => name.startsWith(`${props.path}.`) && !name.endsWith('.subRecipeId')))
// An unsure line with no food starts with its parts, so they can be filled in.
const parts = ref(props.line.imported?.unsure === true && props.line.chips.food.trim() === '')
watch(partError, (failed) => failed && (parts.value = true), { immediate: true, flush: 'sync' })
const showingParts = computed(() => props.line.readable && parts.value)

const picking = ref(false)
const grip = computed(() => ({ kind: 'ingredient', label: `Move ${props.label} of ${props.groupLabel}. Press Alt with the up or down arrow to move it.` }))

const menu = computed<MenuItem[]>(() => [
  ...(props.splittable && !blank.value ? [{ label: 'Put a heading above', icon: 'lucide:heading', onSelect: putHeadingAbove } as MenuItem] : []),
  ...(props.linking
    ? props.line.subRecipe
      ? [
          { label: 'Change the linked recipe', icon: 'lucide:link', onSelect: () => (picking.value = true) } as MenuItem,
          { label: 'Remove the recipe link', icon: 'lucide:unlink', onSelect: () => props.editor.setLineRecipe(props.line, null) } as MenuItem,
        ]
      : [{ label: 'Link a recipe', icon: 'lucide:link', onSelect: () => (picking.value = true) } as MenuItem]
    : []),
])

function putHeadingAbove() {
  open.current.value = null
  const group = props.editor.splitAt('ingredient', props.line.key)
  if (group) return open.openItem('ingredient-heading', group.key)
}

const step = (delta: Delta) => ingredients.stepItem(props.line, delta)
const remove = () => open.remove(props.line.key, () => props.editor.removeLine(props.group, props.line))

function onKeydown(event: KeyboardEvent) {
  const delta = getMoveDelta(event)
  if (delta === null) return
  event.preventDefault()
  step(delta)
}

function paste(event: ClipboardEvent) {
  const field = event.target
  if (!(field instanceof HTMLInputElement) || !field.name.endsWith('.text')) return
  const text = event.clipboardData?.getData('text/plain') ?? ''
  if (moves.pasteIngredients(props.group, props.line, text)) event.preventDefault()
}
</script>

<template>
  <li
    v-bind="buildSortAttributes('ingredient', line.key)"
    :data-item="line.key"
    class="group/item relative border-t border-line"
    @keydown="onKeydown"
    @paste="paste"
  >
    <GutterGrip kind="ingredient" :label="grip.label" />

    <OpenItem
      v-if="isOpen"
      class="my-1"
      :grip="grip"
      :remove-label="blank ? 'Remove this line' : `Remove ${words}`"
      :can-up="canUp"
      :can-down="canDown"
      :menu="menu"
      :menu-label="`More for ${label} of ${groupLabel}`"
      @up="step(-1)"
      @down="step(1)"
      @remove="remove"
      @done="open.close()"
    >
      <div @focusout="editor.leave(line, 'text')">
        <AppField
          :label="label"
          hide-label
          placeholder="2 tbsp olive oil"
          :model-value="line.text"
          :name="`${path}.text`"
          :error="errors[`${path}.text`]"
          autocomplete="off"
          @update:model-value="editor.setLineText(line, $event)"
          @keydown.enter.prevent="$emit('enter')"
        />
      </div>

      <div v-if="showingParts" role="group" :aria-label="`Parts of ${label}`" class="mt-2 grid grid-cols-2 gap-2" data-parts>
        <div data-chip @focusout="editor.leave(line, 'quantity')">
          <AppField label="Quantity" :model-value="line.chips.quantity" :name="`${path}.quantity`" :error="errors[`${path}.quantity`]" autocomplete="off" @update:model-value="editor.setChip(line, 'quantity', $event)" />
        </div>
        <div data-chip>
          <AppSelect label="Unit" :options="unitOptions" :model-value="line.chips.unit" :name="`${path}.unit`" :error="errors[`${path}.unit`]" @update:model-value="editor.setChip(line, 'unit', $event)" />
        </div>
        <div data-chip @focusout="editor.leave(line, 'food')">
          <AppField label="Food" :model-value="line.chips.food" :name="`${path}.food`" :error="errors[`${path}.food`]" autocomplete="off" @update:model-value="editor.setChip(line, 'food', $event)" />
        </div>
        <div data-chip @focusout="editor.leave(line, 'note')">
          <AppField label="Note" :model-value="line.chips.note" :name="`${path}.note`" :error="errors[`${path}.note`]" autocomplete="off" @update:model-value="editor.setChip(line, 'note', $event)" />
        </div>
      </div>

      <div class="flex flex-wrap items-center gap-x-3 text-sm">
        <p v-if="blank" class="py-2 text-ink-muted">Paste a whole list and it splits into lines.</p>
        <p v-else-if="!line.readable" class="py-2 text-ink-muted" data-saved-as-typed>Saved as typed</p>
        <p v-else-if="!showingParts" class="flex flex-wrap gap-x-3 py-2 text-ink-muted" data-read-back>
          <span v-if="shown.amount">Amount <strong class="text-ink">{{ shown.amount }}</strong></span>
          <span v-if="line.chips.food">Food <strong class="text-ink">{{ line.chips.food }}</strong></span>
          <span v-if="line.chips.note">Note <strong class="text-ink">{{ line.chips.note }}</strong></span>
        </p>
        <AppButton
          v-if="line.readable && !blank"
          class="ml-auto"
          variant="quiet"
          small
          :label="parts ? 'Hide the parts' : 'Change the parts'"
          @click="parts = !parts"
        />
      </div>
      <p v-if="line.replaced" class="text-sm text-ink-muted">The text changed, so its parts were read again.</p>
      <p v-if="line.subRecipe" class="text-sm text-ink-muted" data-sub-recipe>Recipe: {{ line.subRecipe.title }}</p>
      <p v-if="errors[`${path}.subRecipeId`]" class="text-sm text-error" role="alert" data-sub-recipe-error>{{ errors[`${path}.subRecipeId`] }}</p>
      <div v-if="line.imported" class="flex flex-wrap items-center gap-2 py-1 text-sm" data-imported-line :data-line-to-check="checking ? doubt : undefined">
        <p class="min-w-0 break-words text-ink-muted">{{ source }}: “<span data-original>{{ line.imported.original }}</span>”</p>
        <AppButton v-if="checking" class="ml-auto" variant="caution" small label="Looks right" :aria-label="`Looks right: ${words}`" @click="editor.markChecked(line)" />
      </div>
    </OpenItem>

    <div v-else :class="checking ? '-mx-3 rounded-[10px] bg-tone-caution px-3' : ''">
      <button
        type="button"
        data-row
        class="kf-focus-host flex min-h-11 w-full flex-wrap content-center items-center gap-x-3.5 py-2 text-left"
        :aria-label="`Edit ${words}`"
        @click="open.openItem('line', line.key)"
      >
        <span class="w-19.5 shrink-0 font-bold tabular-nums">{{ shown.amount }}</span>
        <span class="min-w-0 flex-1 break-words">{{ shown.name }}</span>
        <span v-if="line.subRecipe" class="basis-full text-sm text-ink-muted" data-sub-recipe>Recipe: {{ line.subRecipe.title }}</span>
      </button>
      <p v-for="[name, message] in rowErrors" :key="name" class="pb-2 text-sm text-error" data-row-error>{{ message }}</p>
      <p v-if="errors[`${path}.subRecipeId`]" class="pb-2 text-sm text-error" role="alert" data-sub-recipe-error>{{ errors[`${path}.subRecipeId`] }}</p>
      <div v-if="checking" class="flex flex-wrap items-center gap-2 pb-2 text-[0.9375rem] text-(--kf-caution-ink) sm:pl-23" data-imported-line :data-line-to-check="doubt">
        <p class="min-w-0 flex-1 break-words">{{ source }}: “<span data-original>{{ line.imported!.original }}</span>”</p>
        <AppButton variant="caution" small label="Looks right" :aria-label="`Looks right: ${words}`" @click="editor.markChecked(line)" />
      </div>
    </div>

    <LinkRecipeDialog v-if="linking" v-model:open="picking" :exclude-id="linking.recipeId" @choose="editor.setLineRecipe(line, $event)" />
  </li>
</template>
