<script setup lang="ts">
import { computed } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppMentionTextarea from '@/ui/AppMentionTextarea.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import type { Mention, MentionOption } from '@/ui/mention'
import { buildSortAttributes } from '@/ui/sortable'
import { formatShortDuration } from '../cook/cookTimers'
import { findStepTimes } from '../cook/stepTimes'
import { splitStepIntoPieces } from '../recipeModel'
import { formatShownLine } from './describeLine'
import GutterGrip from './GutterGrip.vue'
import type { Delta } from './moves'
import OpenItem from './OpenItem.vue'
import type { RecipeEditor, StepDraft, StepGroupDraft } from './recipeEditor'
import { getMoveDelta, useEditorMoves } from './useEditorMoves'
import { useOpenItem } from './useOpenItem'

const props = defineProps<{
  editor: RecipeEditor
  group: StepGroupDraft
  step: StepDraft
  path: string
  /** The step's number counted across the groups. */
  number: number
  place: string
  canUp: boolean
  canDown: boolean
  splittable: boolean
  error?: string
}>()

const { steps, announce } = useEditorMoves()
const open = useOpenItem()

const isOpen = computed(() => open.isOpen(props.step.key))
const blank = computed(() => props.step.text.trim() === '')
const grip = computed(() => ({ kind: 'step', label: `Move ${props.place}. Press Alt with the up or down arrow to move it.` }))
const pieces = computed(() =>
  splitStepIntoPieces({ id: props.step.key, text: props.step.text, links: props.step.links.map(({ lineKey, start, length }) => ({ lineId: lineKey, start, length })) }),
)
const linkable = computed(() => props.editor.listLinkableLines())
const linkedKeys = computed(() => [...new Set(props.step.links.map((link) => link.lineKey))])
const chips = computed(() =>
  linkedKeys.value.map((key) => {
    const line = props.editor.draft.ingredientGroups.flatMap((group) => group.lines).find((candidate) => candidate.key === key)
    return { key, name: props.editor.getLinkLabel({ lineKey: key }) || 'a blank line', words: line ? formatShownLine(line) : 'a blank line' }
  }),
)
const additions = computed<MenuItem[]>(() =>
  linkable.value
    .filter((option) => !linkedKeys.value.includes(option.lineKey))
    .map((option) => ({ label: option.label, onSelect: () => props.editor.linkIngredient(props.step, option.lineKey) })),
)
const timers = computed(() => findStepTimes(props.step.text).map((time) => `${formatShortDuration(time.seconds)} timer`))
const menu = computed<MenuItem[]>(() => (props.splittable && !blank.value ? [{ label: 'Put a heading above', icon: 'lucide:heading', onSelect: putHeadingAbove }] : []))

function putHeadingAbove() {
  open.current.value = null
  const group = props.editor.splitAt('step', props.step.key)
  if (group) return open.openItem('step-heading', group.key)
}

const pick = (option: MentionOption, mention: Mention) => props.editor.linkLine(props.step, mention, option.id)
function unlink(lineKey: string) {
  props.editor.unlinkIngredient(props.step, lineKey)
  return open.openItem('step', props.step.key)
}

const move = (delta: Delta) => steps.stepItem(props.step, delta)
const remove = () => open.remove(props.step.key, () => props.editor.removeStep(props.group, props.step))

function onKeydown(event: KeyboardEvent) {
  const delta = getMoveDelta(event)
  if (delta === null) return
  event.preventDefault()
  move(delta)
}
</script>

<template>
  <li v-bind="buildSortAttributes('step', step.key)" :data-item="step.key" class="group/item relative" @keydown="onKeydown">
    <GutterGrip kind="step" :label="grip.label" />

    <OpenItem
      v-if="isOpen"
      :grip="grip"
      :remove-label="blank ? 'Remove this step' : `Remove step ${number}`"
      :can-up="canUp"
      :can-down="canDown"
      :menu="menu"
      :menu-label="`More for ${place}`"
      @up="move(-1)"
      @down="move(1)"
      @remove="remove"
      @done="open.close()"
    >
      <div class="grid grid-cols-[2rem_minmax(0,1fr)] gap-x-2">
        <span class="pt-2 font-heading text-[1.375rem] font-extrabold text-cook-text" aria-hidden="true">{{ number }}</span>
        <div @focusout="editor.leave(step, 'text')">
          <AppMentionTextarea
            :label="`Step ${number}`"
            hide-label
            placeholder="Heat the oil and soften the onion."
            :rows="2"
            :model-value="step.text"
            :name="path"
            :error="error"
            :options="linkable"
            @update:model-value="editor.setStepText(step, $event)"
            @pick="pick"
            @announce="announce"
          />
        </div>
      </div>

      <div class="mt-2 flex flex-wrap items-center gap-2 text-sm">
        <span class="flex items-center font-semibold">Cook mode shows
          <AppInfo label="About linking ingredients"><p>Type @ in a step to link an ingredient, and cook mode shows its amount with the step.</p></AppInfo>
        </span>
        <ul v-if="chips.length > 0" :aria-label="`Ingredients linked in step ${number}`" class="contents">
          <li v-for="chip in chips" :key="chip.key" class="inline-flex min-h-9 items-center rounded-full bg-surface pl-3 ring-1 ring-line-strong">
            <span class="break-words">{{ chip.words }}</span>
            <AppIconButton icon="lucide:x" :label="`Take ${chip.name} off this step`" @click="unlink(chip.key)" />
          </li>
        </ul>
        <span v-for="(timer, at) in timers" :key="at" class="inline-flex min-h-9 items-center gap-1.5 rounded-full bg-surface px-3 ring-1 ring-line-strong" data-step-timer>
          <AppIcon name="lucide:timer" class="size-4" aria-hidden="true" />{{ timer }}
        </span>
        <AppMenu v-if="additions.length > 0" :label="`Add an ingredient to step ${number}`" :items="additions">
          <template #trigger>
            <AppButton class="text-primary" variant="quiet" small icon="lucide:chevron-down" label="Add an ingredient" :aria-label="`Add an ingredient to step ${number}`" />
          </template>
        </AppMenu>
      </div>
    </OpenItem>

    <template v-else>
      <button
        type="button"
        data-row
        class="kf-focus-host grid min-h-11 w-full grid-cols-[2.5rem_minmax(0,1fr)] gap-x-3 text-left lg:grid-cols-[3.25rem_minmax(0,1fr)]"
        :aria-label="`Edit step ${number}: ${step.text.trim()}`"
        @click="open.openItem('step', step.key)"
      >
        <span class="font-heading text-[2.25rem] leading-[0.95] font-extrabold text-cook-text lg:text-[2.75rem]">{{ number }}</span>
        <span class="max-w-[34em] text-[1.0625rem] leading-normal break-words whitespace-pre-line lg:text-[1.1875rem]">
          <template v-for="(piece, at) in pieces" :key="at"><strong v-if="piece.lineId">{{ piece.text }}</strong><template v-else>{{ piece.text }}</template></template>
        </span>
      </button>
      <p v-if="error" class="text-sm text-error" data-row-error>{{ error }}</p>
    </template>
  </li>
</template>
