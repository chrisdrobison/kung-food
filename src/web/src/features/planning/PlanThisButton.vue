<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { useOnline } from '@/features/export/useOnline'
import { fractionOfScale } from '@/features/cookLog/cookLog'
import { factorWords } from '@/features/recipe/servings'
import { parseScale } from '@/features/recipe/recipeView'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { addMeal, failureMessage, needsConnection } from './planningSource'
import { addDays, dayInWords, localDate, mondayOf, weekDays } from './weekDates'

const props = defineProps<{ recipeId: string; title: string; scale: string; offline?: boolean; label?: string; describedby?: string }>()
const emit = defineEmits<{ planned: [] }>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const open = ref(false)
const noteId = props.describedby ?? `plan-this-note-${props.recipeId}`

const day = ref(localDate())
const options = ref<{ label: string; value: string }[]>([])
const planned = ref<string | null>(null)
const working = ref(false)
const problem = ref<string | null>(null)

const scaleWords = computed(() => (props.scale === '1' ? null : factorWords(parseScale(props.scale))))

function show() {
  const today = localDate()
  const thisWeek = mondayOf(today)
  const dates = [...weekDays(thisWeek), ...weekDays(addDays(thisWeek, 7))]
  options.value = dates.map((date) => ({ label: date === today ? `${dayInWords(date)} (today)` : dayInWords(date), value: date }))
  day.value = today
  planned.value = null
  problem.value = null
  open.value = true
}

async function plan() {
  const scale = fractionOfScale(props.scale)
  if (!scale || working.value) return
  working.value = true
  problem.value = null
  try {
    await addMeal(mondayOf(day.value), { day: day.value, kind: 'Recipe', recipeId: props.recipeId, scale })
    planned.value = day.value
    emit('planned')
  } catch (error) {
    problem.value = failureMessage(error)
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
      :disabled="blocked"
      :aria-describedby="blocked ? noteId : undefined"
      data-plan-this
      @click="show"
    />
    <span v-if="blocked && !describedby" :id="noteId" class="text-sm text-ink-muted" data-plan-offline>{{ needsConnection }}</span>
    <AppDialog v-model:open="open" title="Plan this" :description="`Choose a day for ${title}.`">
      <div v-if="planned" class="space-y-3" data-plan-this-done>
        <p>Planned for {{ dayInWords(planned) }}.</p>
        <RouterLink :to="`/plan/${mondayOf(planned)}`" class="inline-flex min-h-(--kf-target) items-center underline" @click="open = false"
          >Open that week</RouterLink
        >
      </div>
      <form v-else id="plan-this-form" class="space-y-3" @submit.prevent="plan">
        <AppSelect v-model="day" label="Day" :options="options" name="day" data-plan-this-day />
        <p v-if="scaleWords" class="text-sm text-ink-muted">Scaled by {{ scaleWords }}</p>
        <AppAlert v-if="problem" data-plan-problem>{{ problem }}</AppAlert>
      </form>
      <template #actions>
        <AppButton variant="secondary" :label="planned ? 'Close' : 'Cancel'" @click="open = false" />
        <AppButton v-if="!planned" type="submit" form="plan-this-form" label="Plan it" :loading="working" data-plan-this-confirm />
      </template>
    </AppDialog>
  </span>
</template>
