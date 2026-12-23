<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { Fraction, PlannedMealDetail, WeekPlanDetail } from '@/api'
import CookLogDialog from '@/features/cookLog/CookLogDialog.vue'
import { formatScaleText, getVerdictTone } from '@/features/cookLog/cookLog'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeCover from '@/features/recipe/cover/RecipeCover.vue'
import { buildPhotoFacts } from '@/features/recipe/photo/recipePhoto'
import { formatFactor, formatMinutes } from '@/features/recipe/servings'
import { parseScale } from '@/features/recipe/recipeModel'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import { buildCookAddress } from './cookAddress'
import PlannedMealConflicts from './PlannedMealConflicts.vue'
import PlanMealDialog from './PlanMealDialog.vue'
import PlanMoveDialog from './PlanMoveDialog.vue'
import { isAwaitingOutcome, compareByPlace, getMealName } from './plannedMeals'
import { formatDayInWords, formatWeekday } from './weekDates'

const props = defineProps<{
  meal: PlannedMealDetail
  week: WeekPlanDetail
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
const confirming = ref(false)
const recording = ref(false)
const skipping = ref(false)

const household = useHouseholdStore()

const name = computed(() => getMealName(props.meal))
const asking = computed(() => isAwaitingOutcome(props.meal, props.today))
const cooked = computed(() => (props.meal.outcome.kind === 'Cooked' ? props.meal.outcome : null))
const leftoverCount = computed(() => props.meal.leftoverIds?.length ?? 0)
const leftoverDays = computed(() =>
  props.week.meals
    .filter((other) => other.leftoversOf === props.meal.id)
    .sort(compareByPlace)
    .map((other) => formatDayInWords(other.day)),
)
const scaleWords = computed(() => {
  const text = formatScaleText(props.meal.scale)
  return text === '1' ? null : formatFactor(parseScale(text))
})
const eaterNames = computed(() =>
  props.meal.eaterIds.map((id) => props.week.eaters.find((eater) => eater.id === id)?.name).filter((eaterName) => eaterName !== undefined),
)

const facts = computed(() =>
  props.meal.photo && props.meal.photo.state !== 'Failed' && props.meal.recipeId
    ? buildPhotoFacts(household.householdId ? { householdId: household.householdId, recipeId: props.meal.recipeId } : null, props.meal.photo)
    : null,
)
const hasTile = computed(() => props.meal.kind !== 'EatingOut' && !props.meal.recipeGone)
const minutes = computed(() => (props.meal.totalMinutes == null ? null : formatMinutes(Number(props.meal.totalMinutes))))

const menuItems = computed<MenuItem[]>(() => {
  const offline = !props.online
  const items: MenuItem[] = []
  if (!props.meal.recipeGone) {
    if (props.meal.kind === 'Recipe') {
      items.push({ label: 'Cook', icon: 'lucide:timer', to: buildCookAddress(props.meal.recipeId!, props.meal.scale, props.week.week, cooked.value ? null : props.meal.id), data: { 'data-planned-cook': '' } })
      items.push({ label: 'Plan leftovers', icon: 'lucide:refrigerator', disabled: offline, data: { 'data-planned-leftovers': '' }, onSelect: () => emit('leftovers') })
    }
    items.push({ label: 'Edit', icon: 'lucide:pencil', disabled: offline, data: { 'data-planned-edit': '' }, onSelect: () => (editing.value = true) })
    items.push({ label: 'Move', icon: 'lucide:calendar-days', disabled: offline, data: { 'data-planned-move': '' }, onSelect: () => (moving.value = true) })
  }
  items.push({ label: 'Remove', icon: 'lucide:trash-2', danger: true, disabled: offline, data: { 'data-planned-remove': '' }, onSelect: ask })
  return items
})

async function answerSkip(skipped: boolean) {
  skipping.value = true
  try {
    await props.skip(skipped)
  } finally {
    skipping.value = false
  }
}

/** Removes the meal, asking first when it has leftovers. */
function ask() {
  if (leftoverCount.value > 0) confirming.value = true
  else void removeMeal()
}

async function removeMeal() {
  confirming.value = false
  await props.remove()
}
</script>

<template>
  <li
    class="grid gap-x-3 gap-y-1"
    :class="hasTile ? 'grid-cols-[3.5rem_minmax(0,1fr)] xl:grid-cols-1' : 'grid-cols-1'"
    data-planned-meal
    :data-meal-id="meal.id"
    :data-kind="meal.kind"
  >
    <RouterLink
      v-if="hasTile"
      :to="`/recipes/${meal.recipeId}`"
      tabindex="-1"
      aria-hidden="true"
      class="block size-14 overflow-hidden rounded-lg xl:aspect-4/3 xl:size-auto xl:w-full"
    >
      <AppPhoto
        v-if="facts"
        fill
        lazy
        data-planned-photo
        alt=""
        sizes="(min-width: 80rem) 10rem, 4rem"
        :width="facts.width"
        :height="facts.height"
        :placeholder="facts.placeholder"
        :avif="facts.sources?.avif"
        :webp="facts.sources?.webp"
        :src="facts.sources?.src"
      />
      <span v-else class="block size-full" data-planned-photo-empty aria-hidden="true">
        <RecipeCover :title="name" />
      </span>
    </RouterLink>
    <div class="min-w-0 space-y-1">
      <div class="flex items-start gap-1">
        <RouterLink
          v-if="meal.kind !== 'EatingOut' && !meal.recipeGone"
          :to="`/recipes/${meal.recipeId}`"
          class="flex min-h-(--kf-target) min-w-0 flex-1 items-center font-semibold no-underline xl:text-sm"
          data-planned-title
          ><span class="min-w-0 [overflow-wrap:anywhere] xl:line-clamp-3">{{ name }}</span></RouterLink
        >
        <span v-else class="flex min-h-(--kf-target) min-w-0 flex-1 items-center font-semibold [overflow-wrap:anywhere] xl:text-sm" data-planned-title>{{ name }}</span>
        <AppMenu :label="`More for ${name}`" :items="menuItems" />
      </div>
      <p v-if="minutes || scaleWords" class="text-sm text-ink-muted">
        <span v-if="minutes" data-planned-time>{{ minutes }}</span>
        <template v-if="minutes && scaleWords"> · </template>
        <span v-if="scaleWords" data-planned-scale>{{ scaleWords }}</span>
      </p>
      <p v-if="meal.kind === 'Leftovers' && meal.sourceDay" class="text-sm text-ink-muted" data-planned-leftovers-of>
        Cooked on {{ formatWeekday(meal.sourceDay) }}
      </p>
      <p v-if="meal.recipeGone" class="text-sm text-ink-muted" data-planned-gone>This recipe was deleted. You can only remove the meal.</p>
      <p v-if="!meal.everyone" class="text-sm break-words text-ink-muted" data-planned-eaters>
        Eating: {{ eaterNames.length > 0 ? eaterNames.join(', ') : 'nobody listed' }}
      </p>
      <p v-if="meal.note" class="text-sm break-words text-ink-muted" data-planned-note>{{ meal.note }}</p>
      <PlannedMealConflicts :name="name" :conflicts="meal.foodConflicts" />
      <div v-if="asking" class="space-y-1" data-planned-ask>
        <p class="text-sm font-medium">How did it go?</p>
        <div class="flex flex-wrap gap-2 xl:flex-col xl:gap-1">
          <AppButton
            small
            variant="secondary"
            label="Record it"
            :aria-label="`Record it for ${name}`"
            :disabled="!online"
            data-planned-record
            @click="recording = true"
          />
          <AppButton
            small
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
        <p class="text-sm font-medium">
          Cooked<span v-if="cooked.cookedOn && cooked.cookedOn !== meal.day" class="font-normal text-ink-muted"> on {{ formatDayInWords(cooked.cookedOn) }}</span>
        </p>
        <ul v-if="(cooked.verdicts ?? []).length > 0" class="flex flex-wrap gap-1" aria-label="Verdicts">
          <li v-for="verdict in cooked.verdicts" :key="verdict.eaterId" class="min-w-0 max-w-full" data-planned-verdict :data-eater-id="verdict.eaterId" :data-verdict="verdict.verdict">
            <AppChip :label="`${verdict.eaterName}: ${verdict.verdict}`" :tone="getVerdictTone(verdict.verdict)" class="max-w-full [&_.truncate]:overflow-visible [&_.truncate]:break-words [&_.truncate]:whitespace-normal" />
          </li>
        </ul>
      </div>
      <div v-else-if="meal.outcome.kind === 'Skipped'" class="flex flex-wrap items-center gap-x-1" data-planned-skipped>
        <p class="text-sm font-medium">Not cooked</p>
        <AppButton
          small
          variant="quiet"
          label="Undo"
          :aria-label="`Undo, ${name} was not cooked`"
          :loading="skipping"
          :disabled="!online"
          data-planned-unskip
          @click="answerSkip(false)"
        />
      </div>
    </div>
    <AppDialog
      v-if="confirming"
      :open="true"
      :title="`Remove ${name}?`"
      @update:open="(now) => !now && (confirming = false)"
    >
      <div data-plan-remove-confirm>
        <p>
          {{ leftoverCount === 1 ? 'Its 1 leftover goes' : `Its ${leftoverCount} leftovers go` }} with it: {{ leftoverDays.join(', ') }}.
        </p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Keep it" @click="confirming = false" />
        <AppButton :label="leftoverCount === 1 ? 'Remove both' : `Remove all ${leftoverCount + 1}`" data-plan-remove-confirm-yes @click="removeMeal" />
      </template>
    </AppDialog>
    <CookLogDialog
      v-if="recording && meal.recipeId"
      v-model:open="recording"
      :recipe-id="meal.recipeId"
      :recipe-title="name"
      :scale="formatScaleText(meal.scale)"
      :cooked-on="meal.day"
      :eater-ids="meal.eaterIds"
      :planned-meal="{ week: week.week, mealId: meal.id }"
      @saved="emit('answered')"
    />
    <PlanMealDialog v-if="editing" v-model:open="editing" :meal="meal" :eaters="week.eaters" :save="edit" />
    <PlanMoveDialog v-if="moving" v-model:open="moving" :meal="meal" :monday="week.week" :meals="week.meals" :place="place" />
  </li>
</template>
