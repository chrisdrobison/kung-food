<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { Fraction, PlannedMealDetail, WeekPlanDetail } from '@/api'
import CookLogDialog from '@/features/cookLog/CookLogDialog.vue'
import { scaleText, verdictTone } from '@/features/cookLog/cookLog'
import { factorWords } from '@/features/recipe/servings'
import { parseScale } from '@/features/recipe/recipeView'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppDialog from '@/ui/AppDialog.vue'
import PlannedMealConflicts from './PlannedMealConflicts.vue'
import PlanMealDialog from './PlanMealDialog.vue'
import PlanMoveDialog from './PlanMoveDialog.vue'
import { asks, byPlace, mealName } from './plannedMeals'
import { dayInWords } from './weekDates'

const props = defineProps<{
  meal: PlannedMealDetail
  week: WeekPlanDetail
  problem?: string | null
  edit: (changes: { scale: Fraction; eaterIds: string[]; note: string | null }) => Promise<boolean>
  place: (day: string, position: number) => Promise<boolean>
  remove: () => Promise<boolean>
  skip: (skipped: boolean) => Promise<boolean>
  today: string
  online: boolean
}>()
const emit = defineEmits<{ leftovers: []; answered: [] }>()

const editing = ref(false)
const moving = ref(false)
const removing = ref(false)
const confirming = ref(false)
const recording = ref(false)
const skipping = ref(false)

const name = computed(() => mealName(props.meal))
const asking = computed(() => asks(props.meal, props.today))
const cooked = computed(() => (props.meal.outcome.kind === 'Cooked' ? props.meal.outcome : null))
const leftoverCount = computed(() => props.meal.leftoverIds?.length ?? 0)
const leftoverDays = computed(() =>
  props.week.meals
    .filter((other) => other.leftoversOf === props.meal.id)
    .sort(byPlace)
    .map((other) => dayInWords(other.day)),
)
const scaleWords = computed(() => {
  const text = scaleText(props.meal.scale)
  return text === '1' ? null : factorWords(parseScale(text))
})
const eaterNames = computed(() =>
  props.meal.eaterIds.map((id) => props.week.eaters.find((eater) => eater.id === id)?.name).filter((eaterName) => eaterName !== undefined),
)

async function answerSkip(skipped: boolean) {
  skipping.value = true
  try {
    await props.skip(skipped)
  } finally {
    skipping.value = false
  }
}

// A meal with leftovers asks first, because they go with it.
function ask() {
  if (leftoverCount.value > 0) confirming.value = true
  else void take()
}

async function take() {
  confirming.value = false
  removing.value = true
  try {
    await props.remove()
  } finally {
    removing.value = false
  }
}
</script>

<template>
  <li class="space-y-2 rounded-lg border border-line bg-surface p-3" data-planned-meal :data-meal-id="meal.id" :data-kind="meal.kind">
    <div class="min-w-0">
      <RouterLink
        v-if="meal.kind !== 'EatingOut' && !meal.recipeGone"
        :to="`/recipes/${meal.recipeId}`"
        class="inline-flex min-h-11 items-center text-lg font-semibold underline break-words"
        data-planned-title
        >{{ name }}</RouterLink
      >
      <span v-else class="block text-lg font-semibold break-words" data-planned-title>{{ name }}</span>
      <span v-if="scaleWords" class="ml-2 text-ink-muted" data-planned-scale>{{ scaleWords }}</span>
      <p v-if="meal.kind === 'Leftovers' && meal.sourceDay" class="text-ink-muted" data-planned-leftovers-of>
        Cooked on {{ dayInWords(meal.sourceDay) }}
      </p>
      <p v-if="meal.recipeGone" class="text-ink-muted" data-planned-gone>This recipe was deleted. You can only remove the meal.</p>
      <p v-if="!meal.everyone" class="text-sm text-ink-muted" data-planned-eaters>
        Eating: {{ eaterNames.length > 0 ? eaterNames.join(', ') : 'nobody listed' }}
      </p>
      <p v-if="meal.note" class="text-sm break-words text-ink-muted" data-planned-note>{{ meal.note }}</p>
      <PlannedMealConflicts :name="name" :conflicts="meal.foodConflicts" />
    </div>
    <div v-if="asking" class="space-y-1" data-planned-ask>
      <p class="font-medium">How did it go?</p>
      <div class="flex flex-wrap gap-1">
        <AppButton
          variant="secondary"
          label="Record it"
          :aria-label="`Record it for ${name}`"
          :disabled="!online"
          data-planned-record
          @click="recording = true"
        />
        <AppButton
          variant="quiet"
          label="Did not cook it"
          :aria-label="`Did not cook it: ${name}`"
          :loading="skipping"
          :disabled="!online"
          data-planned-skip
          @click="answerSkip(true)"
        />
      </div>
    </div>
    <div v-else-if="cooked" class="space-y-1" data-planned-cooked>
      <p class="font-medium">
        Cooked<span v-if="cooked.cookedOn && cooked.cookedOn !== meal.day" class="font-normal text-ink-muted"> on {{ dayInWords(cooked.cookedOn) }}</span>
      </p>
      <ul v-if="(cooked.verdicts ?? []).length > 0" class="flex flex-wrap gap-2" aria-label="Verdicts">
        <li v-for="verdict in cooked.verdicts" :key="verdict.eaterId" data-planned-verdict :data-eater-id="verdict.eaterId" :data-verdict="verdict.verdict">
          <AppChip :label="`${verdict.eaterName}: ${verdict.verdict}`" :tone="verdictTone(verdict.verdict)" />
        </li>
      </ul>
    </div>
    <div v-else-if="meal.outcome.kind === 'Skipped'" class="flex flex-wrap items-center gap-1" data-planned-skipped>
      <p class="font-medium">Not cooked</p>
      <AppButton
        variant="quiet"
        label="Undo"
        :aria-label="`Undo, ${name} was not cooked`"
        :loading="skipping"
        :disabled="!online"
        data-planned-unskip
        @click="answerSkip(false)"
      />
    </div>
    <div class="flex flex-wrap gap-1">
      <template v-if="!meal.recipeGone">
        <AppButton
          v-if="meal.kind === 'Recipe'"
          variant="quiet"
          label="Cook"
          :to="`/recipes/${meal.recipeId}/cook`"
          :aria-label="`Cook ${name}`"
          data-planned-cook
        />
        <AppButton
          v-if="meal.kind === 'Recipe'"
          variant="quiet"
          label="Plan leftovers"
          :aria-label="`Plan leftovers of ${name}`"
          data-planned-leftovers
          :disabled="!online"
          @click="emit('leftovers')"
        />
        <AppButton variant="quiet" label="Edit" :aria-label="`Edit ${name}`" data-planned-edit :disabled="!online" @click="editing = true" />
        <AppButton variant="quiet" label="Move" :aria-label="`Move ${name}`" data-planned-move :disabled="!online" @click="moving = true" />
      </template>
      <AppButton
        variant="quiet"
        label="Remove"
        :aria-label="`Remove ${name}`"
        :loading="removing"
        :disabled="!online"
        data-planned-remove
        @click="ask"
      />
    </div>
    <AppDialog
      v-if="confirming"
      :open="true"
      :title="`Remove ${name}?`"
      description="Leftovers planned of a meal go when it goes."
      @update:open="(now) => !now && (confirming = false)"
    >
      <div data-plan-remove-confirm>
        <p>
          {{ leftoverCount === 1 ? 'Its 1 leftover goes' : `Its ${leftoverCount} leftovers go` }} with it: {{ leftoverDays.join(', ') }}.
        </p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Keep it" @click="confirming = false" />
        <AppButton :label="leftoverCount === 1 ? 'Remove both' : `Remove all ${leftoverCount + 1}`" data-plan-remove-confirm-yes @click="take" />
      </template>
    </AppDialog>
    <CookLogDialog
      v-if="recording && meal.recipeId"
      v-model:open="recording"
      :recipe-id="meal.recipeId"
      :scale="scaleText(meal.scale)"
      :cooked-on="meal.day"
      :eater-ids="meal.eaterIds"
      :planned-meal="{ week: week.week, mealId: meal.id }"
      @saved="emit('answered')"
    />
    <PlanMealDialog v-if="editing" v-model:open="editing" :meal="meal" :eaters="week.eaters" :save="edit" :problem="problem" />
    <PlanMoveDialog v-if="moving" v-model:open="moving" :meal="meal" :monday="week.week" :meals="week.meals" :place="place" :problem="problem" />
  </li>
</template>
