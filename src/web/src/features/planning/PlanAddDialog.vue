<script setup lang="ts">
import { computed, ref } from 'vue'
import type { NewPlannedMeal, PlannedMealDetail } from '@/api'
import { pickerSearchMaxLength, useRecipePicker } from '@/features/recipe/useRecipePicker'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppLongRows from '@/ui/AppLongRows.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { findLeftoverSources } from './plannedMeals'
import { formatDayInWords } from './weekDates'

const props = defineProps<{
  day: string
  /** Every meal of the week, for the meals leftovers can be of. */
  meals: PlannedMealDetail[]
  /** Instead of "Add a meal on" the day. */
  title?: string
  /** Whether the meal was kept. */
  add: (meal: NewPlannedMeal) => Promise<boolean>
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ leftovers: [] }>()

const canLeftovers = computed(() => findLeftoverSources(props.meals, props.day).length > 0)

const { draft, text, rows, loading, loadFailure } = useRecipePicker(open)
const working = ref(false)

async function choose(meal: NewPlannedMeal) {
  if (working.value) return
  working.value = true
  try {
    if (await props.add(meal)) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" :title="title ?? `Add a meal on ${formatDayInWords(day)}`">
    <div class="space-y-3" data-plan-add-dialog>
      <AppButton variant="secondary" label="Eating out" :disabled="working" data-plan-add-eating-out @click="choose({ day, kind: 'EatingOut' })" />
      <AppButton
        v-if="canLeftovers"
        variant="secondary"
        label="Leftovers"
        :disabled="working"
        data-plan-add-leftovers
        @click="emit('leftovers')"
      />
      <p v-else class="text-sm text-ink-muted" data-plan-leftovers-hint>Leftovers can be planned for a meal earlier in the same week.</p>
      <AppSearchField v-model="draft" label="Search recipes" :maxlength="pickerSearchMaxLength" data-plan-add-search @clear="draft = ''" />
      <AppAlert v-if="loadFailure">{{ loadFailure.message }}</AppAlert>
      <p v-else-if="loading" class="text-ink-muted">Loading recipes…</p>
      <p v-else-if="text && rows.length === 0" class="text-ink-muted">No recipes match that search.</p>
      <ul v-else class="grid gap-2">
        <AppLongRows v-slot="{ item: recipe }" :items="rows" :label="(recipe) => recipe.title">
          <li>
            <AppButton
              variant="secondary"
              class="w-full justify-start!"
              :label="recipe.title"
              :disabled="working"
              :data-recipe-id="recipe.id"
              data-plan-add-result
              @click="choose({ day, kind: 'Recipe', recipeId: recipe.id })"
            />
          </li>
        </AppLongRows>
      </ul>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
    </template>
  </AppDialog>
</template>
