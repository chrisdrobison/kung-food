<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { Fraction, PlannedMealDetail, WeekPlanDetail } from '@/api'
import { scaleText } from '@/features/cookLog/cookLog'
import { factorWords } from '@/features/recipe/servings'
import { parseScale } from '@/features/recipe/recipeView'
import AppButton from '@/ui/AppButton.vue'
import PlanMealDialog from './PlanMealDialog.vue'
import PlanMoveDialog from './PlanMoveDialog.vue'

const props = defineProps<{
  meal: PlannedMealDetail
  week: WeekPlanDetail
  problem?: string | null
  edit: (changes: { scale: Fraction; eaterIds: string[]; note: string | null }) => Promise<boolean>
  place: (day: string, position: number) => Promise<boolean>
  remove: () => Promise<boolean>
  online: boolean
}>()

const editing = ref(false)
const moving = ref(false)
const removing = ref(false)

const name = computed(() => props.meal.title ?? 'Eating out')
const scaleWords = computed(() => {
  const text = scaleText(props.meal.scale)
  return text === '1' ? null : factorWords(parseScale(text))
})
const eaterNames = computed(() =>
  props.meal.eaterIds.map((id) => props.week.eaters.find((eater) => eater.id === id)?.name).filter((eaterName) => eaterName !== undefined),
)

async function take() {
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
        v-if="meal.kind === 'Recipe' && !meal.recipeGone"
        :to="`/recipes/${meal.recipeId}`"
        class="inline-flex min-h-11 items-center text-lg font-semibold underline break-words"
        data-planned-title
        >{{ name }}</RouterLink
      >
      <span v-else class="block text-lg font-semibold break-words" data-planned-title>{{ name }}</span>
      <span v-if="scaleWords" class="ml-2 text-ink-muted" data-planned-scale>{{ scaleWords }}</span>
      <p v-if="meal.recipeGone" class="text-ink-muted" data-planned-gone>This recipe was deleted. You can only remove the meal.</p>
      <p v-if="!meal.everyone" class="text-sm text-ink-muted" data-planned-eaters>
        Eating: {{ eaterNames.length > 0 ? eaterNames.join(', ') : 'nobody listed' }}
      </p>
      <p v-if="meal.note" class="text-sm break-words text-ink-muted" data-planned-note>{{ meal.note }}</p>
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
        @click="take"
      />
    </div>
    <PlanMealDialog v-if="editing" v-model:open="editing" :meal="meal" :eaters="week.eaters" :save="edit" :problem="problem" />
    <PlanMoveDialog v-if="moving" v-model:open="moving" :meal="meal" :monday="week.week" :meals="week.meals" :place="place" :problem="problem" />
  </li>
</template>
