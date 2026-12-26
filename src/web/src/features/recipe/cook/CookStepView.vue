<script setup lang="ts">
import { computed } from 'vue'
import type { Rational } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import AppInfo from '@/ui/AppInfo.vue'
import IngredientAmount from '../IngredientAmount.vue'
import { describeShownIngredient, formatIngredientLabel, splitStepIntoPieces, weightNote, type Ingredient, type UnitView, type WeightUnit } from '../recipeModel'
import type { CookStep } from './cookSteps'
import CookStepTimer from './CookStepTimer.vue'
import { formatRange, formatShortDuration } from './cookTimers'
import { findStepTimes, type StepTime } from './stepTimes'
import type { TimerRow } from './useCookTimers'

const props = defineProps<{
  entry: CookStep
  step: number
  total: number
  ingredients: ReadonlyMap<string, Ingredient>
  /** The step's lines, listed under it; none on a wide screen, where the column has them. */
  listed: Ingredient[]
  factor: Rational
  units: UnitView
  weightUnit: WeightUnit
  timers: TimerRow[]
  soundOn: boolean
}>()
const emit = defineEmits<{
  start: [time: StepTime]
  pause: [id: string]
  resume: [id: string]
  addMinute: [id: string]
  cancel: [id: string]
  toggleSound: []
}>()

const pieces = computed(() => splitStepIntoPieces(props.entry.step))
const describeLine = (ingredient: Ingredient) => describeShownIngredient(ingredient, props.factor, props.units, props.weightUnit)

/** Each time of the step, with its timer while that runs or is paused. */
const times = computed(() =>
  findStepTimes(props.entry.step.text).map((time) => ({ time, row: props.timers.find((row) => row.start === time.start && row.state !== 'done') })),
)
const running = computed(() => times.value.filter((entry) => entry.row))
const offered = computed(() => times.value.filter((entry) => !entry.row))

const textSize = computed(() => (props.entry.step.text.length > 240 ? 'clamp(1.375rem, 1.1rem + 1.2vw, 1.875rem)' : 'clamp(1.6875rem, 1.2rem + 2vw, 2.375rem)'))
</script>

<template>
  <div>
    <p v-if="entry.group" class="mb-1 font-semibold text-ink-muted" data-cook-group>{{ entry.group }}</p>
    <h1 tabindex="-1" class="flex items-baseline gap-2 outline-none" data-cook-heading><span class="sr-only">Step </span><span class="text-[3.375rem] leading-none text-primary lg:text-[5.25rem]">{{ step }}</span> <span class="font-sans text-base font-semibold text-ink-muted">of {{ total }}</span></h1>
    <p class="mt-3 break-words whitespace-pre-line" :style="{ fontSize: textSize, lineHeight: 1.42 }" data-cook-text>
      <template v-for="(piece, at) in pieces" :key="at">
        <strong v-if="piece.lineIds?.some((id) => ingredients.has(id))" class="font-bold" data-step-link>{{ piece.text }}</strong>
        <template v-else>{{ piece.text }}</template>
      </template>
    </p>
    <section v-if="listed.length > 0" class="mt-5" aria-label="Ingredients for this step" data-step-ingredients>
      <ul class="divide-y divide-line border-y border-line text-lg">
        <li v-for="ingredient in listed" :key="ingredient.id" class="flex gap-3 py-2.5" data-step-ingredient>
          <IngredientAmount class="w-23 shrink-0 font-bold tabular-nums" data-amount :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" />
          <div class="min-w-0 [overflow-wrap:anywhere]">
            <span data-name>{{ formatIngredientLabel(ingredient) }}</span>
            <span v-if="describeLine(ingredient).tasteAdjust" class="block text-sm text-ink-muted" data-taste-adjust>taste and adjust</span>
            <span v-if="describeLine(ingredient).notScaled" class="block text-sm text-ink-muted" data-not-scaled>not scaled</span>
          </div>
        </li>
      </ul>
      <div v-if="listed.some((ingredient) => describeLine(ingredient).estimate)" class="mt-1 flex justify-end">
        <AppInfo label="About estimated weights" portal="#kf-night"><p data-weight-note>{{ weightNote }}</p></AppInfo>
      </div>
    </section>
    <div v-if="running.length > 0" class="mt-6 space-y-6">
      <CookStepTimer
        v-for="{ row } in running"
        :key="row!.id"
        :row="row!"
        :compact="running.length > 1"
        :sound-on="soundOn"
        @pause="emit('pause', row!.id)"
        @resume="emit('resume', row!.id)"
        @add-minute="emit('addMinute', row!.id)"
        @cancel="emit('cancel', row!.id)"
        @toggle-sound="emit('toggleSound')"
      />
    </div>
    <div v-if="offered.length > 0" class="mt-6 flex flex-wrap gap-3">
      <AppButton
        v-for="{ time } in offered"
        :key="time.start"
        class="min-h-15! px-5! text-lg text-primary! ring-2! ring-primary!"
        variant="secondary"
        icon="lucide:timer"
        data-time-button
        :data-time-start="time.start"
        @click="emit('start', time)"
      >
        <span>Start {{ formatShortDuration(time.seconds) }}<span v-if="time.upper !== null" class="sr-only">, the lower end of {{ formatRange(time.seconds, time.upper) }}</span></span>
      </AppButton>
    </div>
  </div>
</template>
