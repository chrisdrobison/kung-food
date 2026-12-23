<script setup lang="ts">
import { computed } from 'vue'
import type { PlannedMealDetail } from '@/api'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import PlannedMealTile from './PlannedMealTile.vue'
import type { Placing } from './usePlacing'
import { formatDayInWords, formatShortDay } from './weekDates'

const props = defineProps<{
  day: string
  meals: readonly PlannedMealDetail[]
  eaters: readonly { id: string; name: string }[]
  today: string
  online: boolean
  openMealId: string | null
  draggable: boolean
  placing: Placing
  chooseTone: (eaterId: string) => number
}>()
const emit = defineEmits<{ add: []; open: [meal: PlannedMealDetail]; record: [meal: PlannedMealDetail] }>()

const weekday = computed(() => formatShortDay(props.day).split(' ')[0])
const number = computed(() => formatShortDay(props.day).split(' ')[1])
const holds = computed(() => props.placing.held !== null)
/** Whether every meal of the day takes a held recipe beside it, so a row's own button already says so. */
const onlyAdds = computed(() => holds.value && !props.meals.some((meal) => props.placing.isSwappable(meal)))
const takes = computed(() => props.placing.canTake(props.day))
const isTarget = computed(() => props.placing.over?.day === props.day && props.placing.over.mealId === null)
const addName = computed(() => {
  const words = formatDayInWords(props.day)
  if (holds.value) return `Put ${props.placing.held!.title} on ${words}`
  return props.meals.length === 0 ? `Add a dinner on ${words}` : `Add another meal on ${words}`
})

function pressAdd() {
  if (holds.value) props.placing.put(props.day)
  else emit('add')
}

/** Puts what is held on the day when its own ground is pressed, not a button or link in it. */
function pressDay(event: Event) {
  if (holds.value && !(event.target as Element).closest('button, a')) props.placing.put(props.day)
}

function takeOver(event: Event) {
  if (!takes.value) return
  event.preventDefault()
  props.placing.hover({ day: props.day, mealId: null })
}

function leave(event: DragEvent) {
  if (!(event.currentTarget as Element).contains(event.relatedTarget as Node | null) && props.placing.over?.day === props.day) props.placing.hover(null)
}

function drop(event: Event) {
  if (!takes.value) return
  event.preventDefault()
  props.placing.put(props.day)
}
</script>

<template>
  <li
    class="@container grid min-w-0 grid-cols-[2.5rem_minmax(0,1fr)_auto] content-start items-start gap-x-2.5 gap-y-1 py-1.5 lg:gap-y-2 lg:grid-cols-[minmax(0,1fr)_auto] lg:gap-x-0 lg:rounded-lg lg:py-0"
    :class="[isTarget ? 'bg-tint' : '', placing.dragged && !takes && placing.dragged.day !== day ? 'opacity-45' : '']"
    data-plan-day
    :data-date="day"
    :data-today="day === today ? 'true' : undefined"
    @click="pressDay"
    @dragenter="takeOver"
    @dragover="takeOver"
    @dragleave="leave"
    @drop="drop"
  >
    <div class="col-start-1 row-start-1 min-w-0 self-stretch lg:col-span-2 lg:col-start-1">
      <h2
        class="flex min-h-(--kf-control-sm) flex-col justify-center rounded-lg px-1 text-sm font-semibold max-lg:items-center max-lg:py-0.5 lg:flex-row lg:items-center lg:justify-start lg:gap-1.5"
        :class="day === today ? 'bg-primary text-(--kf-on-primary) lg:border-b-2 lg:border-primary lg:px-1.5' : 'lg:rounded-none lg:border-b-2 lg:border-line lg:px-0'"
      >
        <span class="sr-only">{{ formatDayInWords(day) }}</span>
        <span class="flex flex-col items-center leading-tight whitespace-nowrap lg:flex-row lg:gap-1" aria-hidden="true"><span>{{ weekday }}</span> <span class="text-base font-bold">{{ number }}</span></span>
        <span v-if="day === today" class="text-xs font-normal max-lg:sr-only @max-[7.5rem]:sr-only" data-plan-today>Today</span>
      </h2>
    </div>

    <ul v-if="meals.length > 0" class="col-start-2 row-start-1 min-w-0 space-y-3 lg:col-span-2 lg:col-start-1 lg:row-start-2">
      <PlannedMealTile
        v-for="meal in meals"
        :key="meal.id"
        :meal="meal"
        :eaters="eaters"
        :today="today"
        :online="online"
        :open="openMealId === meal.id"
        :draggable="draggable"
        :placing="placing"
        :choose-tone="chooseTone"
        @open="emit('open', meal)"
        @record="emit('record', meal)"
      />
    </ul>

    <AppIconButton
      v-if="meals.length > 0"
      class="col-start-3 row-start-1 lg:z-1 lg:col-start-2 lg:justify-self-end"
      :class="[day === today ? 'lg:text-(--kf-on-primary)' : '', onlyAdds ? 'max-lg:hidden' : '']"
      icon="lucide:plus"
      :label="addName"
      :disabled="!online"
      data-plan-add
      @click="pressAdd"
    />
    <button
      v-else
      type="button"
      class="col-span-2 col-start-2 row-start-1 flex min-h-12 min-w-0 cursor-pointer flex-wrap items-center gap-3 rounded-lg border-2 border-dashed border-line-strong px-3 py-1 text-left text-sm disabled:cursor-default disabled:opacity-60 lg:col-start-1 lg:row-start-2 lg:min-h-20 lg:flex-col lg:flex-nowrap lg:justify-center lg:gap-0.5 lg:px-1 lg:py-2 lg:@min-[6.5rem]:aspect-square lg:text-center"
      :aria-label="addName"
      :disabled="!online"
      data-plan-add
      @click="pressAdd"
    >
      <AppIcon name="lucide:plus" class="size-5 shrink-0" aria-hidden="true" />
      <span class="flex min-w-0 flex-[1_1_5rem] flex-col lg:flex-none">
        <span class="font-semibold [overflow-wrap:anywhere]" :class="holds && !isTarget ? 'max-lg:hidden' : ''">{{ isTarget ? 'Let go to plan it' : holds ? 'Put here' : 'Add a dinner' }}</span>
        <span v-if="!isTarget" class="text-xs text-ink-muted [overflow-wrap:anywhere]" :class="holds ? 'lg:hidden' : ''">Nothing planned</span>
      </span>
      <span v-if="holds" class="shrink-0 rounded-full border border-line-strong bg-surface px-3 py-1 font-semibold lg:hidden" aria-hidden="true">Put here</span>
    </button>

    <p
      v-if="isTarget && meals.length > 0"
      class="col-span-2 col-start-2 rounded-lg border-2 border-dashed border-primary p-2 text-center text-sm font-semibold lg:col-start-1"
    >
      Let go to plan it
    </p>
  </li>
</template>
