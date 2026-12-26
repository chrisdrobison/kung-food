<script setup lang="ts">
import { computed, type Ref } from 'vue'
import { buildTimerId, formatClock, formatShortDuration, formatSpokenDuration, getMillisecondsLeft, type CookTimer } from './cook/cookTimers'
import { findStepTimes, type StepTime } from './cook/stepTimes'
import type { Rational } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import AppTextPopover from '@/ui/AppTextPopover.vue'
import { describeShownIngredient, formatIngredientLabel, formatSpokenEstimate, splitStepIntoPieces, type Ingredient, type StepGroup, type StepPiece, type UnitView, type WeightUnit } from './recipeModel'
import StepIngredientLines from './StepIngredientLines.vue'

/** The recipe's timers, when steps can start them. */
export interface StepTimers {
  find: (id: string) => CookTimer | undefined
  now: Ref<number>
}

const props = defineProps<{ stepGroups: StepGroup[]; ingredients: Map<string, Ingredient>; groupTitles: Map<string, string>; factor: Rational; units: UnitView; weightUnit: WeightUnit; timers?: StepTimers }>()
const emit = defineEmits<{ time: [step: number, time: StepTime] }>()

/** The lines the piece names that the recipe still has. */
const listLines = (piece: StepPiece) => (piece.lineIds ?? []).flatMap((id) => props.ingredients.get(id) ?? [])

/** The lines as a screen reader says them, each with its group when there are several. */
const describeLines = (lines: Ingredient[]) =>
  lines
    .map((line) => {
      const { text, estimate } = describeShownIngredient(line, props.factor, props.units, props.weightUnit)
      const group = lines.length > 1 ? props.groupTitles.get(line.id) : undefined
      return `${estimate ? formatSpokenEstimate(text) : text} ${formatIngredientLabel(line)}${group ? ` (${group})` : ''}`.trim()
    })
    .join(', ')

const groups = computed(() => {
  let before = 0
  return props.stepGroups.map((group) => {
    const steps = group.steps.map((step, at) => ({
      step,
      number: before + at + 1,
      pieces: splitStepIntoPieces(step).map((piece) => ({ text: piece.text, lines: listLines(piece) })),
      times: props.timers ? findStepTimes(step.text) : [],
    }))
    before += group.steps.length
    return { ...group, start: steps[0]?.number, steps }
  })
})

const findTimer = (step: number, time: StepTime) => props.timers?.find(buildTimerId({ step, start: time.start }))
function formatButtonText(step: number, time: StepTime) {
  const timer = findTimer(step, time)
  if (!timer) return `Start ${formatShortDuration(time.seconds)}`
  return timer.state === 'done' ? 'Done' : formatClock(getMillisecondsLeft(timer, props.timers!.now.value))
}
const formatButtonName = (step: number, time: StepTime) => {
  const timer = findTimer(step, time)
  return timer ? `${formatSpokenDuration(time.seconds)} timer ${timer.state}. Show it` : undefined
}
</script>

<template>
  <section v-for="group in groups" :key="group.id" class="mb-7 last:mb-0">
    <h3 v-if="group.title" class="mb-3 text-lg">{{ group.title }}</h3>
    <ol :start="group.start" role="list" class="space-y-7.5">
      <li v-for="{ step, number, pieces, times } in group.steps" :key="step.id" tabindex="-1" :data-step="number" class="grid scroll-mt-4 grid-cols-[2.5rem_minmax(0,1fr)] gap-x-3 lg:grid-cols-[3.25rem_minmax(0,1fr)]">
        <span class="font-heading text-[2.25rem] leading-[0.95] font-extrabold text-cook-text lg:text-[2.75rem]" data-step-number>{{ number }}</span>
        <div class="min-w-0">
          <p class="max-w-[34em] text-[1.0625rem] leading-normal break-words whitespace-pre-line lg:text-[1.1875rem]" data-step-text>
            <template v-for="(piece, at) in pieces" :key="at">
              <AppTextPopover v-if="piece.lines.length > 0" data-step-link :aria-describedby="`${step.id}-link-${at}`">
                <template #default>{{ piece.text }}</template>
                <template #content><StepIngredientLines :lines="piece.lines" :group-titles="groupTitles" :factor="factor" :units="units" :weight-unit="weightUnit" /></template>
              </AppTextPopover>
              <template v-else>{{ piece.text }}</template>
            </template>
          </p>
          <div v-if="times.length > 0" class="mt-3 flex flex-wrap gap-2">
            <AppButton
              v-for="time in times"
              :key="time.start"
              variant="secondary"
              class="text-primary tabular-nums"
              icon="lucide:timer"
              :label="formatButtonText(number, time)"
              :aria-label="formatButtonName(number, time)"
              data-step-timer
              :data-timer-state="findTimer(number, time)?.state ?? 'idle'"
              @click="emit('time', number, time)"
            />
          </div>
        </div>
      </li>
    </ol>
    <div hidden>
      <template v-for="{ step, pieces } in group.steps" :key="step.id">
        <template v-for="(piece, at) in pieces" :key="at">
          <span v-if="piece.lines.length > 0" :id="`${step.id}-link-${at}`">Ingredient: {{ describeLines(piece.lines) }}</span>
        </template>
      </template>
    </div>
  </section>
</template>
