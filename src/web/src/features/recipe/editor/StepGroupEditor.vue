<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import type { RecipeEditor, StepDraft, StepGroupDraft } from './recipeEditor'
import { focusField } from './useRecipeSave'

const props = defineProps<{
  editor: RecipeEditor
  group: StepGroupDraft
  index: number
  errors: Record<string, string>
}>()

const root = ref<HTMLElement | null>(null)
const path = computed(() => `stepGroups[${props.index}]`)
const label = computed(() => `step group ${props.index + 1}`)
const stepName = (at: number) => `${path.value}.steps[${at}]`

function addStep() {
  props.editor.addStep(props.group)
  return focusField(root.value, stepName(props.group.steps.length - 1))
}

function remove(step: StepDraft, at: number) {
  props.editor.removeStep(props.group, step)
  const next = props.group.steps.length === 0 ? `${path.value}.add-step` : stepName(Math.min(at, props.group.steps.length - 1))
  return focusField(root.value, next)
}
</script>

<template>
  <section ref="root" role="group" :aria-label="label" class="space-y-3 rounded-lg border border-line-strong p-3">
    <AppField
      :label="`Name of ${label}`"
      hint="Optional, such as Sauce"
      :model-value="group.name"
      :name="`${path}.name`"
      :error="errors[`${path}.name`]"
      autocomplete="off"
      @update:model-value="editor.set(group, 'name', $event)"
    />
    <ol class="space-y-3">
      <li v-for="(step, at) in group.steps" :key="step.key" class="space-y-2 rounded-lg border border-line bg-surface p-3">
        <AppTextarea
          :label="`Step ${at + 1}`"
          :model-value="step.text"
          :name="stepName(at)"
          :error="errors[stepName(at)]"
          @update:model-value="editor.set(step, 'text', $event)"
        />
        <AppButton variant="quiet" label="Remove" :aria-label="`Remove step ${at + 1} of ${label}`" @click="remove(step, at)" />
      </li>
    </ol>
    <AppButton variant="secondary" label="Add a step" :name="`${path}.add-step`" @click="addStep" />
  </section>
</template>
