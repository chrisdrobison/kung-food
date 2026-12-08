<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppField from '@/ui/AppField.vue'
import AppSortable from '@/ui/AppSortable.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import { sortItem } from '@/ui/sortable'
import type { RecipeEditor, StepDraft, StepGroupDraft } from './recipeEditor'
import { moveDelta, useEditorMoves } from './useEditorMoves'
import { focusField } from './useRecipeSave'

const props = defineProps<{
  editor: RecipeEditor
  group: StepGroupDraft
  index: number
  errors: Record<string, string>
}>()

const { steps } = useEditorMoves()
const root = ref<HTMLElement | null>(null)
const path = computed(() => `stepGroups[${props.index}]`)
const label = computed(() => `step group ${props.index + 1}`)
const stepName = (at: number) => `${path.value}.steps[${at}]`

function addStep() {
  props.editor.addStep(props.group)
  return focusField(root.value, stepName(props.group.steps.length - 1))
}

function keydown(event: KeyboardEvent) {
  const delta = moveDelta(event)
  if (delta === null) return
  event.preventDefault()
  steps.stepGroup(props.group, delta)
}

function stepKeydown(event: KeyboardEvent, step: StepDraft) {
  const delta = moveDelta(event)
  if (delta === null || props.editor.isPlaceholderStep(props.group, step)) return
  event.preventDefault()
  steps.stepItem(step, delta)
}

function remove(step: StepDraft, at: number) {
  props.editor.removeStep(props.group, step)
  const next = props.group.steps.length === 0 ? `${path.value}.add-step` : stepName(Math.min(at, props.group.steps.length - 1))
  return focusField(root.value, next)
}
</script>

<template>
  <section
    ref="root"
    v-bind="sortItem('step-group', group.key)"
    role="group"
    :aria-label="label"
    class="space-y-3 rounded-lg border border-line-strong p-3"
  >
    <div class="flex items-end gap-2" @keydown="keydown">
      <AppDragHandle kind="step-group" :aria-label="`Move ${label}. Press Alt with the up or down arrow to move it.`" />
      <AppField
        class="min-w-0 flex-1"
        :label="`Name of ${label}`"
        hint="Optional, such as Sauce"
        :model-value="group.name"
        :name="`${path}.name`"
        :error="errors[`${path}.name`]"
        autocomplete="off"
        @update:model-value="editor.set(group, 'name', $event)"
      />
    </div>
    <AppSortable tag="ol" kind="step" :list-id="group.key" class="min-h-2 space-y-3" @move="steps.dropItem">
      <li
        v-for="(step, at) in group.steps"
        :key="step.key"
        v-bind="sortItem('step', step.key)"
        class="space-y-2 rounded-lg border border-line bg-surface p-3"
        @keydown="stepKeydown($event, step)"
      >
        <div class="flex items-end gap-2">
          <AppDragHandle
            v-if="!editor.isPlaceholderStep(group, step)"
            kind="step"
            :aria-label="`Move step ${at + 1} of ${label}. Press Alt with the up or down arrow to move it.`"
          />
          <AppTextarea
            class="min-w-0 flex-1"
            :label="`Step ${at + 1}`"
            :model-value="step.text"
            :name="stepName(at)"
            :error="errors[stepName(at)]"
            @update:model-value="editor.set(step, 'text', $event)"
          />
        </div>
        <AppButton variant="quiet" label="Remove" :aria-label="`Remove step ${at + 1} of ${label}`" @click="remove(step, at)" />
      </li>
    </AppSortable>
    <div class="flex flex-wrap gap-3">
      <AppButton variant="secondary" label="Add a step" :name="`${path}.add-step`" @click="addStep" />
      <AppButton
        v-if="editor.canRemoveStepGroup.value"
        variant="quiet"
        label="Remove group"
        :aria-label="`Remove ${label}. Its steps move to the adjacent group.`"
        @click="steps.removeGroup(group)"
      />
    </div>
  </section>
</template>
