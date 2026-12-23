<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { useOnline } from '@/features/export/useOnline'
import { parseScaleFraction } from '@/features/cookLog/cookLog'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppSelect from '@/ui/AppSelect.vue'
import type { AppIconName } from '@/ui/icons'
import { useErrorToast } from '@/ui/useErrorToast'
import { addMeal, getFailureMessage, needsConnection } from './planningSource'
import { addDays, formatDayInWords, getTodayDate, getMonday, listWeekDays } from './weekDates'

const props = defineProps<{ recipeId: string; title: string; scale: string; offline?: boolean; label?: string; describedby?: string; icon?: AppIconName }>()
const emit = defineEmits<{ planned: [] }>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const open = ref(false)
const noteId = props.describedby ?? `plan-this-note-${props.recipeId}`

const day = ref(getTodayDate())
const options = ref<{ label: string; value: string }[]>([])
const planned = ref<string | null>(null)
const working = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem)

function show() {
  const today = getTodayDate()
  const thisWeek = getMonday(today)
  const dates = [...listWeekDays(thisWeek), ...listWeekDays(addDays(thisWeek, 7))]
  options.value = dates.map((date) => ({ label: date === today ? `${formatDayInWords(date)} (today)` : formatDayInWords(date), value: date }))
  day.value = today
  planned.value = null
  problem.value = null
  open.value = true
}

async function plan() {
  const scale = parseScaleFraction(props.scale)
  if (!scale || working.value) return
  working.value = true
  problem.value = null
  try {
    await addMeal(getMonday(day.value), { day: day.value, kind: 'Recipe', recipeId: props.recipeId, scale })
    planned.value = day.value
    emit('planned')
  } catch (error) {
    problem.value = getFailureMessage(error)
  } finally {
    working.value = false
  }
}
</script>

<template>
  <span class="inline-flex flex-col">
    <AppButton
      variant="secondary"
      :label="label ?? 'Plan this'"
      :icon="icon"
      :disabled="blocked"
      :aria-describedby="blocked ? noteId : undefined"
      data-plan-this
      @click="show"
    />
    <span v-if="blocked && !describedby" :id="noteId" class="text-sm text-ink-muted" data-plan-offline>{{ needsConnection }}</span>
    <AppDialog v-model:open="open" :title="`Plan ${title}`">
      <div v-if="planned" class="space-y-3" data-plan-this-done>
        <p>Planned for {{ formatDayInWords(planned) }}.</p>
        <RouterLink :to="`/plan/${getMonday(planned)}`" class="inline-flex min-h-(--kf-target) items-center underline" @click="open = false"
          >Open that week</RouterLink
        >
      </div>
      <form v-else id="plan-this-form" class="space-y-3" @submit.prevent="plan">
        <AppSelect v-model="day" label="Day" :options="options" name="day" data-plan-this-day />
      </form>
      <template #actions>
        <AppButton variant="secondary" :label="planned ? 'Close' : 'Cancel'" @click="open = false" />
        <AppButton v-if="!planned" type="submit" form="plan-this-form" label="Plan it" :loading="working" data-plan-this-confirm />
      </template>
    </AppDialog>
  </span>
</template>
