<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import type { NewPlannedMeal, PlannedMealDetail, RecipeListItem } from '@/api'
import { useRecipeList } from '@/features/recipe/useRecipes'
import { useRecipeSearch } from '@/features/recipe/useRecipeSearch'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { sourcesFor } from './plannedMeals'
import { dayInWords } from './weekDates'

const props = defineProps<{
  day: string
  /** Every meal of the week, for the meals leftovers can be of. */
  meals: PlannedMealDetail[]
  /** Whether the meal was kept. */
  add: (meal: NewPlannedMeal) => Promise<boolean>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ leftovers: [] }>()

const canLeftovers = computed(() => sourcesFor(props.meals, props.day).length > 0)

const searchPause = 250
const searchMaxLength = 200

// Only read while the dialog is open, so it always shows the household's recipes as they are now.
const everyRecipe = shallowRef<ReturnType<typeof useRecipeList> | null>(null)
watch(
  open,
  (now) => {
    if (now) everyRecipe.value = useRecipeList()
  },
  { immediate: true },
)

const draft = ref('')
const text = ref('')
let timer: ReturnType<typeof setTimeout> | undefined
watch(draft, (next) => {
  clearTimeout(timer)
  timer = setTimeout(() => (text.value = next.trim()), searchPause)
})
onBeforeUnmount(() => clearTimeout(timer))

const working = ref(false)
watch(open, (now) => {
  if (now) return
  clearTimeout(timer)
  draft.value = text.value = ''
})

const noTags = ref<string[]>([])
const search = useRecipeSearch(text, noTags)

const all = computed(() => everyRecipe.value?.data.value ?? [])
const rows = computed<RecipeListItem[]>(() => (text.value ? (search.results.value ?? []) : all.value))
const loading = computed(() => (text.value ? search.searching.value && !search.results.value : everyRecipe.value?.status.value === 'loading'))
const loadFailure = computed(() =>
  text.value ? search.failure.value : everyRecipe.value?.status.value === 'failed' ? everyRecipe.value.failure.value : null,
)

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
  <AppDialog v-model:open="open" :title="`Add a meal on ${dayInWords(day)}`" description="Choose a recipe, or eating out.">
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
      <AppSearchField v-model="draft" label="Search recipes" :maxlength="searchMaxLength" data-plan-add-search @clear="draft = ''" />
      <AppAlert v-if="problem" data-plan-problem>{{ problem }}</AppAlert>
      <AppAlert v-if="loadFailure">{{ loadFailure.message }}</AppAlert>
      <p v-else-if="loading" class="text-ink-muted">Loading recipes…</p>
      <p v-else-if="rows.length === 0" class="text-ink-muted">{{ text ? 'No recipes match that search.' : 'There are no recipes to plan yet.' }}</p>
      <ul v-else class="grid gap-2">
        <li v-for="recipe in rows" :key="recipe.id">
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
      </ul>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
    </template>
  </AppDialog>
</template>
