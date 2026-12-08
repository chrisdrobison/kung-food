<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import IngredientLineEditor from './IngredientLineEditor.vue'
import type { IngredientGroupDraft, LineDraft, RecipeEditor } from './recipeEditor'
import { focusField } from './useRecipeSave'

const props = defineProps<{
  editor: RecipeEditor
  group: IngredientGroupDraft
  index: number
  errors: Record<string, string>
}>()

const root = ref<HTMLElement | null>(null)
const path = computed(() => `ingredientGroups[${props.index}]`)
const label = computed(() => `ingredient group ${props.index + 1}`)
const lineText = (at: number) => `${path.value}.lines[${at}].text`

function addLine() {
  props.editor.addLine(props.group)
  return focusField(root.value, lineText(props.group.lines.length - 1))
}

function enter(at: number) {
  if (at < props.group.lines.length - 1) return focusField(root.value, lineText(at + 1))
  if (props.group.lines[at]!.text.trim()) return addLine()
}

function remove(line: LineDraft, at: number) {
  props.editor.removeLine(props.group, line)
  const next = props.group.lines.length === 0 ? `${path.value}.add-line` : lineText(Math.min(at, props.group.lines.length - 1))
  return focusField(root.value, next)
}
</script>

<template>
  <section ref="root" role="group" :aria-label="label" class="space-y-3 rounded-lg border border-line-strong p-3">
    <AppField
      :label="`Name of ${label}`"
      hint="Optional, such as Marinade"
      :model-value="group.name"
      :name="`${path}.name`"
      :error="errors[`${path}.name`]"
      autocomplete="off"
      @update:model-value="editor.set(group, 'name', $event)"
    />
    <ul class="space-y-3">
      <IngredientLineEditor
        v-for="(line, at) in group.lines"
        :key="line.key"
        :editor="editor"
        :line="line"
        :path="`${path}.lines[${at}]`"
        :label="`Ingredient ${at + 1}`"
        :group-label="label"
        :errors="errors"
        @enter="enter(at)"
        @remove="remove(line, at)"
      />
    </ul>
    <AppButton variant="secondary" label="Add a line" :name="`${path}.add-line`" @click="addLine" />
  </section>
</template>
