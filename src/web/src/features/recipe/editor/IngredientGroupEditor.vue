<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppField from '@/ui/AppField.vue'
import AppMenu from '@/ui/AppMenu.vue'
import AppSortable from '@/ui/AppSortable.vue'
import { buildSortAttributes } from '@/ui/sortable'
import IngredientLineEditor from './IngredientLineEditor.vue'
import type { IngredientGroupDraft, LineDraft, RecipeEditor } from './recipeEditor'
import { getMoveDelta, useEditorMoves } from './useEditorMoves'
import { focusField } from './useRecipeSave'

const props = defineProps<{
  editor: RecipeEditor
  group: IngredientGroupDraft
  index: number
  errors: Record<string, string>
  linking?: { recipeId?: string }
}>()

const { ingredients } = useEditorMoves()
const root = ref<HTMLElement | null>(null)
const path = computed(() => `ingredientGroups[${props.index}]`)
const label = computed(() => `ingredient group ${props.index + 1}`)
const buildLineTextPath = (at: number) => `${path.value}.lines[${at}].text`

function addLine() {
  props.editor.addLine(props.group)
  return focusField(root.value, buildLineTextPath(props.group.lines.length - 1))
}

function enter(at: number) {
  if (at < props.group.lines.length - 1) return focusField(root.value, buildLineTextPath(at + 1))
  if (props.group.lines[at]!.text.trim()) return addLine()
}

function onKeydown(event: KeyboardEvent) {
  const delta = getMoveDelta(event)
  if (delta === null) return
  event.preventDefault()
  ingredients.stepGroup(props.group, delta)
}

function remove(line: LineDraft, at: number) {
  props.editor.removeLine(props.group, line)
  const next = props.group.lines.length === 0 ? `${path.value}.add-line` : buildLineTextPath(Math.min(at, props.group.lines.length - 1))
  return focusField(root.value, next)
}
</script>

<template>
  <section ref="root" v-bind="buildSortAttributes('ingredient-group', group.key)" role="group" :aria-label="label" class="space-y-2">
    <div class="flex items-center gap-1" @keydown="onKeydown">
      <AppDragHandle
        kind="ingredient-group"
        :aria-label="`Move ${label}. Press Alt with the up or down arrow to move it.`"
      />
      <AppField
        class="min-w-0 flex-1"
        :label="`Name of ${label}`"
        hide-label
        placeholder="Group name"
        input-class="font-semibold"
        :model-value="group.name"
        :name="`${path}.name`"
        :error="errors[`${path}.name`]"
        autocomplete="off"
        @update:model-value="editor.set(group, 'name', $event)"
      />
      <AppMenu
        v-if="editor.canRemoveIngredientGroup.value"
        :label="`More for ${label}`"
        :items="[{ label: 'Remove group, keep its lines', icon: 'lucide:trash-2', danger: true, onSelect: () => ingredients.removeGroup(group) }]"
      />
      <span v-else class="min-w-(--kf-control-sm)" />
    </div>
    <AppSortable tag="ul" kind="ingredient" :list-id="group.key" class="min-h-2 space-y-2 pl-6" @move="ingredients.dropItem">
      <IngredientLineEditor
        v-for="(line, at) in group.lines"
        :key="line.key"
        :editor="editor"
        :line="line"
        :group="group"
        :path="`${path}.lines[${at}]`"
        :label="`Ingredient ${at + 1}`"
        :group-label="label"
        :placeholder="editor.isPlaceholderLine(group, line)"
        :errors="errors"
        :linking="linking"
        @enter="enter(at)"
        @remove="remove(line, at)"
      />
    </AppSortable>
    <div class="ml-14">
      <AppButton variant="quiet" icon="lucide:plus" label="Add a line" :name="`${path}.add-line`" @click="addLine" />
    </div>
  </section>
</template>
