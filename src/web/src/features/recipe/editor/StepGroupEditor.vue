<script setup lang="ts">
import { computed } from 'vue'
import AppSortable from '@/ui/AppSortable.vue'
import { buildSortAttributes } from '@/ui/sortable'
import HeadingEditor from './HeadingEditor.vue'
import type { RecipeEditor, StepDraft, StepGroupDraft } from './recipeEditor'
import StepEditor from './StepEditor.vue'
import { useEditorMoves } from './useEditorMoves'
import { useOpenItem } from './useOpenItem'

const props = defineProps<{
  editor: RecipeEditor
  group: StepGroupDraft
  index: number
  errors: Record<string, string>
}>()

const { steps } = useEditorMoves()
const open = useOpenItem()
const path = computed(() => `stepGroups[${props.index}]`)
const label = computed(() => `step group ${props.index + 1}`)
const groups = computed(() => props.editor.draft.stepGroups)
const error = computed(() => props.errors[`${path.value}.name`])
const headed = computed(() => props.group.name.trim() !== '' || open.isOpen(props.group.key) || error.value !== undefined)
const stepsBefore = computed(() => groups.value.slice(0, props.index).reduce((count, group) => count + group.steps.length, 0))
const stepCount = computed(() => groups.value.reduce((count, group) => count + group.steps.length, 0))

const addAfter = (step?: StepDraft) => open.openNew('step', () => props.editor.addStep(props.group, step).key)

function enterHeading() {
  if (props.group.name.trim() === '') return open.close()
  const first = props.group.steps[0]
  return first ? open.openItem('step', first.key) : addAfter()
}

function removeHeading() {
  open.current.value = null
  steps.removeGroup(props.group)
}
</script>

<template>
  <section v-bind="buildSortAttributes('step-group', group.key)" role="group" :aria-label="label">
    <HeadingEditor
      v-if="headed"
      :editor="editor"
      :group="group"
      kind="step-heading"
      :label="label"
      :path="path"
      :error="error"
      :index="index"
      :count="groups.length"
      @step="steps.stepGroup(group, $event)"
      @remove="removeHeading"
      @enter="enterHeading"
    />
    <AppSortable tag="ol" kind="step" :list-id="group.key" class="mb-5.5 min-h-2 space-y-4" @move="steps.dropItem">
      <StepEditor
        v-for="(step, at) in group.steps"
        :key="step.key"
        :editor="editor"
        :group="group"
        :step="step"
        :path="`${path}.steps[${at}]`"
        :number="stepsBefore + at + 1"
        :place="`step ${at + 1} of ${label}`"
        :can-up="stepsBefore + at > 0"
        :can-down="stepsBefore + at < stepCount - 1"
        :splittable="at > 0 || group.name.trim() === ''"
        :error="errors[`${path}.steps[${at}]`]"
      />
    </AppSortable>
  </section>
</template>
