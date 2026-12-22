<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppField from '@/ui/AppField.vue'
import AppMenu from '@/ui/AppMenu.vue'
import AppMentionTextarea from '@/ui/AppMentionTextarea.vue'
import AppSortable from '@/ui/AppSortable.vue'
import type { Mention, MentionOption } from '@/ui/mention'
import { buildSortAttributes } from '@/ui/sortable'
import type { LinkSpan } from './linkSpans'
import type { RecipeEditor, StepDraft, StepGroupDraft } from './recipeEditor'
import { getMoveDelta, useEditorMoves } from './useEditorMoves'
import { focusField } from './useRecipeSave'

const props = defineProps<{
  editor: RecipeEditor
  group: StepGroupDraft
  index: number
  errors: Record<string, string>
}>()

const { steps, announce } = useEditorMoves()
const root = ref<HTMLElement | null>(null)
const path = computed(() => `stepGroups[${props.index}]`)
const label = computed(() => `step group ${props.index + 1}`)
const buildStepPath = (at: number) => `${path.value}.steps[${at}]`

function addStep() {
  props.editor.addStep(props.group)
  return focusField(root.value, buildStepPath(props.group.steps.length - 1))
}

function onKeydown(event: KeyboardEvent) {
  const delta = getMoveDelta(event)
  if (delta === null) return
  event.preventDefault()
  steps.stepGroup(props.group, delta)
}

function onStepKeydown(event: KeyboardEvent, step: StepDraft) {
  const delta = getMoveDelta(event)
  if (delta === null || props.editor.isPlaceholderStep(props.group, step)) return
  event.preventDefault()
  steps.stepItem(step, delta)
}

const linkOptions = computed(() => props.editor.listLinkableLines())

function pick(step: StepDraft, option: MentionOption, mention: Mention) {
  props.editor.linkLine(step, mention, option.id)
}

function removeLink(step: StepDraft, link: LinkSpan, at: number) {
  props.editor.removeLink(step, link)
  return focusField(root.value, buildStepPath(at))
}

function remove(step: StepDraft, at: number) {
  props.editor.removeStep(props.group, step)
  const next = props.group.steps.length === 0 ? `${path.value}.add-step` : buildStepPath(Math.min(at, props.group.steps.length - 1))
  return focusField(root.value, next)
}
</script>

<template>
  <section ref="root" v-bind="buildSortAttributes('step-group', group.key)" role="group" :aria-label="label" class="space-y-2">
    <div class="flex items-center gap-1" @keydown="onKeydown">
      <AppDragHandle kind="step-group" :aria-label="`Move ${label}. Press Alt with the up or down arrow to move it.`" />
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
        v-if="editor.canRemoveStepGroup.value"
        :label="`More for ${label}`"
        :items="[{ label: 'Remove group, keep its steps', icon: 'lucide:trash-2', danger: true, onSelect: () => steps.removeGroup(group) }]"
      />
      <span v-else class="min-w-(--kf-control-sm)" />
    </div>
    <AppSortable tag="ol" kind="step" :list-id="group.key" class="min-h-2 space-y-2" @move="steps.dropItem">
      <li
        v-for="(step, at) in group.steps"
        :key="step.key"
        v-bind="buildSortAttributes('step', step.key)"
        class="space-y-2"
        @keydown="onStepKeydown($event, step)"
      >
        <div class="flex items-start gap-1">
          <AppDragHandle
            v-if="!editor.isPlaceholderStep(group, step)"
            kind="step"
            class="mt-1"
            :aria-label="`Move step ${at + 1} of ${label}. Press Alt with the up or down arrow to move it.`"
          />
          <span v-else class="min-w-(--kf-control-sm)" />
          <span class="w-5 shrink-0 pt-2 text-center font-semibold text-ink-muted" aria-hidden="true">{{ at + 1 }}</span>
          <AppMentionTextarea
            class="min-w-0 flex-1"
            :label="`Step ${at + 1}`"
            hide-label
            :rows="2"
            :model-value="step.text"
            :name="buildStepPath(at)"
            :error="errors[buildStepPath(at)]"
            :options="linkOptions"
            @update:model-value="editor.setStepText(step, $event)"
            @pick="(option, mention) => pick(step, option, mention)"
            @announce="announce"
          />
          <AppMenu
            :label="`More for step ${at + 1} of ${label}`"
            :items="[{ label: 'Remove', icon: 'lucide:trash-2', danger: true, onSelect: () => remove(step, at) }]"
          />
        </div>
        <ul v-if="step.links.length > 0" :aria-label="`Ingredients linked in step ${at + 1}`" class="ml-14 flex flex-wrap gap-2">
          <li
            v-for="link in step.links"
            :key="`${link.lineKey}:${link.start}`"
            class="inline-flex items-center rounded-full bg-sunken pl-3 ring-1 ring-line"
          >
            <span>{{ editor.getLinkLabel(link) || 'a blank line' }}</span>
            <AppButton
              variant="quiet"
              label="✕"
              :aria-label="`Remove the link to ${editor.getLinkLabel(link) || 'a blank line'} from step ${at + 1}`"
              @click="removeLink(step, link, at)"
            />
          </li>
        </ul>
      </li>
    </AppSortable>
    <div class="ml-8">
      <AppButton variant="quiet" icon="lucide:plus" label="Add a step" :name="`${path}.add-step`" @click="addStep" />
    </div>
  </section>
</template>
