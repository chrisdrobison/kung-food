<script setup lang="ts">
import { computed } from 'vue'
import AppSortable from '@/ui/AppSortable.vue'
import { buildSortAttributes } from '@/ui/sortable'
import HeadingEditor from './HeadingEditor.vue'
import IngredientLineEditor from './IngredientLineEditor.vue'
import type { IngredientGroupDraft, LineDraft, RecipeEditor } from './recipeEditor'
import { useEditorMoves } from './useEditorMoves'
import { useOpenItem } from './useOpenItem'

const props = defineProps<{
  editor: RecipeEditor
  group: IngredientGroupDraft
  index: number
  errors: Record<string, string>
  linking?: { recipeId?: string }
}>()

const { ingredients } = useEditorMoves()
const open = useOpenItem()
const path = computed(() => `ingredientGroups[${props.index}]`)
const label = computed(() => `ingredient group ${props.index + 1}`)
const groups = computed(() => props.editor.draft.ingredientGroups)
const error = computed(() => props.errors[`${path.value}.name`])
const headed = computed(() => props.group.name.trim() !== '' || open.isOpen(props.group.key) || error.value !== undefined)
const linesBefore = computed(() => groups.value.slice(0, props.index).reduce((count, group) => count + group.lines.length, 0))
const lineCount = computed(() => groups.value.reduce((count, group) => count + group.lines.length, 0))

const addAfter = (line?: LineDraft) => open.openNew('line', () => props.editor.addLine(props.group, line).key)

function enterLine(line: LineDraft, at: number) {
  const next = props.group.lines[at + 1]
  if (next) return open.openItem('line', next.key)
  if (line.text.trim()) return addAfter(line)
}

function enterHeading() {
  if (props.group.name.trim() === '') return open.close()
  const first = props.group.lines[0]
  return first ? open.openItem('line', first.key) : addAfter()
}

function removeHeading() {
  open.current.value = null
  ingredients.removeGroup(props.group)
}
</script>

<template>
  <section v-bind="buildSortAttributes('ingredient-group', group.key)" role="group" :aria-label="label">
    <HeadingEditor
      v-if="headed"
      :editor="editor"
      :group="group"
      kind="ingredient-heading"
      :label="label"
      :path="path"
      :error="error"
      :index="index"
      :count="groups.length"
      @step="ingredients.stepGroup(group, $event)"
      @remove="removeHeading"
      @enter="enterHeading"
    />
    <AppSortable tag="ul" kind="ingredient" :list-id="group.key" class="mb-5.5 min-h-2" @move="ingredients.dropItem">
      <IngredientLineEditor
        v-for="(line, at) in group.lines"
        :key="line.key"
        :editor="editor"
        :line="line"
        :group="group"
        :path="`${path}.lines[${at}]`"
        :label="`Ingredient ${at + 1}`"
        :group-label="label"
        :can-up="linesBefore + at > 0"
        :can-down="linesBefore + at < lineCount - 1"
        :splittable="at > 0 || group.name.trim() === ''"
        :errors="errors"
        :linking="linking"
        @enter="enterLine(line, at)"
      />
    </AppSortable>
  </section>
</template>
