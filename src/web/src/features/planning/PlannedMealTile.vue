<script setup lang="ts">
import { computed, useId } from 'vue'
import type { PlannedMealDetail } from '@/api'
import { formatScaleText } from '@/features/cookLog/cookLog'
import { parseScale } from '@/features/recipe/recipeModel'
import { formatFactor } from '@/features/recipe/scale/servings'
import { formatMinutes } from '@/shared/formatMinutes'
import VerdictMark from '@/features/recipe/verdicts/VerdictMark.vue'
import AppIcon from '@/ui/AppIcon.vue'
import MealPicture from './MealPicture.vue'
import MealWarnings from './MealWarnings.vue'
import { getMealIcon, getMealName, isAwaitingOutcome } from './plannedMeals'
import type { Placing } from './usePlacing'
import { formatDayInWords, formatWeekday } from '@/shared/weekDates'

const props = defineProps<{
  meal: PlannedMealDetail
  eaters: readonly { id: string; name: string }[]
  today: string
  online: boolean
  /** Whether the meal's panel is open. */
  open: boolean
  draggable: boolean
  placing: Placing
  chooseTone: (eaterId: string) => number
}>()
const emit = defineEmits<{ open: []; record: [] }>()

const factsId = useId()
const name = computed(() => getMealName(props.meal))
const hasPicture = computed(() => !!props.meal.recipeId && !props.meal.recipeGone)
/** A meal with no recipe, which shows an icon for a picture and its note in place of a time. */
const plain = computed(() => !props.meal.recipeId && !props.meal.recipeGone)
const hasPhoto = computed(() => !!props.meal.photo && props.meal.photo.state !== 'Failed')
const cooked = computed(() => (props.meal.outcome.kind === 'Cooked' ? props.meal.outcome : null))
const minutes = computed(() => (props.meal.totalMinutes == null ? null : formatMinutes(Number(props.meal.totalMinutes))))
const scaleWords = computed(() => {
  const text = formatScaleText(props.meal.scale)
  return text === '1' || props.meal.kind !== 'Recipe' ? null : formatFactor(parseScale(text))
})
const eaterNames = computed(() =>
  props.meal.eaterIds.map((id) => props.eaters.find((eater) => eater.id === id)?.name).filter((each) => each !== undefined),
)

const hasMore = computed(
  () => !props.meal.everyone || (!!props.meal.note && !plain.value) || props.meal.foodConflicts.length > 0 || isAwaitingOutcome(props.meal, props.today),
)
const swaps = computed(() => props.placing.isSwappable(props.meal))
const holds = computed(() => props.placing.held !== null)
const buttonName = computed(() => {
  const day = formatDayInWords(props.meal.day)
  const recipe = props.placing.held?.title
  if (!recipe) return `${name.value}, ${day}`
  return swaps.value ? `Swap ${name.value} for ${recipe} on ${day}` : `Put ${recipe} on ${day}`
})
const isTarget = computed(() => props.placing.over?.mealId === props.meal.id)

function press() {
  if (holds.value) props.placing.put(props.meal.day, props.meal)
  else emit('open')
}

function startDrag(event: DragEvent) {
  event.dataTransfer?.setData('text/plain', name.value)
  props.placing.startMealDrag(props.meal)
}

/** Takes a held recipe over a dinner it can replace; anything else is left to the day. */
function takeOver(event: Event) {
  if (!swaps.value) return
  event.preventDefault()
  event.stopPropagation()
  props.placing.hover({ day: props.meal.day, mealId: props.meal.id })
}

function drop(event: Event) {
  if (!swaps.value) return
  event.preventDefault()
  event.stopPropagation()
  props.placing.put(props.meal.day, props.meal)
}
</script>

<template>
  <li class="min-w-0 space-y-1 lg:space-y-1.5" data-planned-meal :data-meal-id="meal.id" :data-kind="meal.kind">
    <div
      class="relative [&_img]:pointer-events-none"
      :class="placing.dragged?.id === meal.id ? 'opacity-50' : ''"
      :draggable="draggable ? 'true' : undefined"
      @dragstart="startDrag"
      @dragend="placing.endDrag()"
      @dragenter="takeOver"
      @dragover="takeOver"
      @drop="drop"
    >
      <button
        type="button"
        class="flex w-full min-w-0 cursor-pointer items-center gap-3 rounded-lg text-left max-lg:flex-wrap lg:flex-col lg:items-stretch lg:gap-1.5"
        :class="[open ? 'outline-2 outline-offset-2 outline-primary' : '', holds ? 'lg:outline-2 lg:outline-offset-2 lg:outline-dashed lg:outline-line-strong' : '']"
        :aria-label="buttonName"
        :aria-describedby="factsId"
        :aria-expanded="holds ? undefined : open"
        data-meal-button
        @click="press"
      >
        <span
          v-if="hasPicture"
          class="block h-11.75 w-15.5 shrink-0 overflow-hidden rounded-lg lg:aspect-square lg:h-auto lg:w-full"
          :data-planned-photo="hasPhoto ? '' : undefined"
          :data-planned-photo-empty="hasPhoto ? undefined : ''"
        >
          <MealPicture :recipe-id="meal.recipeId!" :title="name" :photo="meal.photo" />
        </span>
        <span
          v-else-if="plain"
          class="flex h-11.75 w-15.5 shrink-0 items-center justify-center rounded-lg bg-tint lg:aspect-square lg:h-auto lg:w-full"
          aria-hidden="true"
          data-planned-icon
        >
          <AppIcon :name="getMealIcon(meal)" class="size-6 text-ink-muted" />
        </span>
        <span class="min-w-0 flex-[1_1_5rem] lg:flex-initial">
          <span class="line-clamp-3 leading-snug font-semibold [overflow-wrap:anywhere] lg:text-sm" data-planned-title>{{ name }}</span>
          <span :id="factsId" class="block text-sm text-ink-muted [overflow-wrap:anywhere]">
            <span v-if="meal.recipeGone" class="block" data-planned-gone>This recipe was deleted.</span>
            <span v-if="cooked" class="flex flex-wrap items-center gap-x-2 gap-y-1" data-planned-cooked>
              <span class="font-medium text-ink">Cooked</span>
              <span
                v-for="verdict in cooked.verdicts ?? []"
                :key="verdict.eaterId"
                data-planned-verdict
                :data-eater-id="verdict.eaterId"
                :data-verdict="verdict.verdict"
              >
                <VerdictMark :name="verdict.eaterName" :verdict="verdict.verdict" :tone="chooseTone(verdict.eaterId)" />
              </span>
            </span>
            <span v-else-if="meal.outcome.kind === 'Skipped'" class="block font-medium text-ink" data-planned-skipped>Not cooked</span>
            <span v-else-if="meal.kind === 'Leftovers' && meal.sourceDay" class="block" data-planned-leftovers-of>Cooked on {{ formatWeekday(meal.sourceDay) }}</span>
            <span v-else-if="plain && meal.note" class="line-clamp-2" data-planned-note>{{ meal.note }}</span>
            <span v-else-if="!meal.recipeGone && (minutes || scaleWords)" class="block">
              <span v-if="minutes" data-planned-time>{{ minutes }}</span>
              <template v-if="minutes && scaleWords"> · </template>
              <span v-if="scaleWords" data-planned-scale>{{ scaleWords }}</span>
            </span>
          </span>
        </span>
        <span
          v-if="holds"
          class="min-w-20 shrink-0 rounded-full border border-line-strong bg-surface px-3 py-1 text-center text-sm font-semibold lg:hidden"
          aria-hidden="true"
          >{{ swaps ? 'Swap' : 'Put here' }}</span
        >
      </button>
      <span
        v-if="isTarget"
        class="pointer-events-none absolute inset-0 flex items-center justify-center rounded-lg border-2 border-dashed border-primary bg-surface/90 p-1 text-center text-sm font-semibold"
        >Let go to swap</span
      >
    </div>
    <div v-if="hasMore" class="space-y-1 lg:space-y-1.5" :class="hasPicture ? 'max-lg:pl-18.5' : ''">
      <p v-if="!meal.everyone" class="text-sm text-ink-muted [overflow-wrap:anywhere]" data-planned-eaters>
        Eating: {{ eaterNames.length > 0 ? eaterNames.join(', ') : 'nobody listed' }}
      </p>
      <p v-if="meal.note && !plain" class="line-clamp-2 text-sm text-ink-muted [overflow-wrap:anywhere]" data-planned-note>{{ meal.note }}</p>
      <div v-if="meal.foodConflicts.length > 0" class="lg:space-y-1">
        <MealWarnings :conflicts="meal.foodConflicts" boxed="lg" />
      </div>
      <div v-if="isAwaitingOutcome(meal, today)" data-planned-ask>
        <button
          type="button"
          class="kf-hit cursor-pointer text-left text-sm font-semibold text-primary underline disabled:cursor-default disabled:opacity-60"
          :aria-label="`How was it? ${name}`"
          :disabled="!online"
          data-planned-record
          @click="emit('record')"
        >
          How was it?
        </button>
      </div>
    </div>
  </li>
</template>
