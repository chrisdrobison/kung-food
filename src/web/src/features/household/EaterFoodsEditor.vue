<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import type { EaterFoodRequest, EaterSummary, FoodExclusionKind, KnownFoodDetail } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { findFoods, saveEaterFoods } from './eaterFoodsSource'
import { maxFoodsPerEater } from './foodLimits'

const props = defineProps<{ eater: EaterSummary; offline: boolean }>()
const emit = defineEmits<{ saved: [eater: EaterSummary] }>()

const kindOptions = [
  { label: 'Allergy', value: 'Allergy' },
  { label: 'Does not eat it', value: 'Avoids' },
]

const text = ref('')
const found = ref<KnownFoodDetail[] | null>(null)
const searching = ref(false)
const saving = ref(false)
const problem = ref<string | null>(null)
const announcement = ref('')

const kept = computed(() => new Set(props.eater.foods.map((food) => food.food)))
const choices = computed(() => (found.value ?? []).filter((food) => !kept.value.has(food.id)))
const full = computed(() => props.eater.foods.length >= maxFoodsPerEater)

let pending: AbortController | undefined
let timer: ReturnType<typeof setTimeout> | undefined

watch(text, (value) => {
  clearTimeout(timer)
  pending?.abort()
  if (!value.trim()) {
    found.value = null
    searching.value = false
    return
  }
  searching.value = true
  timer = setTimeout(async () => {
    pending = new AbortController()
    const mine = pending
    try {
      const answer = await findFoods(value.trim(), mine.signal)
      if (mine.signal.aborted) return
      found.value = answer
      problem.value = null
    } catch (error) {
      if (mine.signal.aborted) return
      found.value = null
      problem.value = failureOf(error).message
    } finally {
      if (!mine.signal.aborted) searching.value = false
    }
  }, 250)
})

onBeforeUnmount(() => {
  clearTimeout(timer)
  pending?.abort()
})

const requestOf = (foods: EaterSummary['foods']): EaterFoodRequest[] => foods.map((food) => ({ food: food.food, kind: food.kind }))

async function save(foods: EaterFoodRequest[], said: string) {
  if (saving.value) return false
  saving.value = true
  problem.value = null
  try {
    emit('saved', await saveEaterFoods(props.eater.id, foods))
    announcement.value = said
    return true
  } catch (error) {
    problem.value = failureOf(error).message
    return false
  } finally {
    saving.value = false
  }
}

async function add(food: KnownFoodDetail, kind: FoodExclusionKind) {
  if (await save([...requestOf(props.eater.foods), { food: food.id, kind }], `${food.name} was added for ${props.eater.name}.`)) {
    text.value = ''
    found.value = null
  }
}

const change = (food: string, name: string, kind: string) =>
  save(
    requestOf(props.eater.foods).map((entry) => (entry.food === food ? { ...entry, kind: kind as FoodExclusionKind } : entry)),
    `${name} was changed for ${props.eater.name}.`,
  )

const remove = (food: string, name: string) =>
  save(
    requestOf(props.eater.foods).filter((entry) => entry.food !== food),
    `${name} was removed for ${props.eater.name}.`,
  )
</script>

<template>
  <section :aria-label="`Foods ${eater.name} does not eat`" class="space-y-3 py-4" data-eater-foods-editor :data-eater-id="eater.id">
    <h3 class="font-semibold" data-eater-name>{{ eater.name }}</h3>
    <p class="sr-only" role="status" aria-live="polite" data-eater-foods-announcement>{{ announcement }}</p>

    <p v-if="eater.foods.length === 0" class="text-ink-muted" data-eater-foods-none>No foods are kept for {{ eater.name }}.</p>
    <ul v-else class="divide-y divide-line">
      <li v-for="food in eater.foods" :key="food.food" class="flex flex-wrap items-end justify-between gap-3 py-2" data-eater-food :data-food="food.food" :data-kind="food.kind">
        <AppSelect
          class="min-w-0 flex-1"
          :label="food.name"
          :model-value="food.kind"
          :options="kindOptions"
          :disabled="offline || saving"
          @update:model-value="change(food.food, food.name, $event)"
        />
        <AppButton
          variant="quiet"
          label="Remove"
          :aria-label="`Remove ${food.name} for ${eater.name}`"
          :disabled="offline || saving"
          data-eater-food-remove
          @click="remove(food.food, food.name)"
        />
      </li>
    </ul>

    <p v-if="full" class="text-ink-muted" data-eater-foods-full>
      {{ eater.name }} has {{ maxFoodsPerEater }} foods, the most that can be kept. Remove one to add another.
    </p>
    <template v-else-if="!offline">
      <AppSearchField
        v-model="text"
        :label="`Find a food ${eater.name} does not eat`"
        :maxlength="100"
        clear-label="Clear the food search"
        @clear="text = ''"
      />
      <p v-if="searching" class="text-ink-muted" data-eater-food-searching>Looking for foods…</p>
      <p v-else-if="found && choices.length === 0" class="text-ink-muted" data-eater-food-nothing>
        {{ found.length === 0 ? 'The catalogue has no food by that name.' : 'Every food found is already kept.' }}
      </p>
      <ul v-if="choices.length > 0" class="divide-y divide-line" data-eater-food-results>
        <li v-for="food in choices" :key="food.id" class="flex flex-wrap items-center justify-between gap-2 py-2" data-eater-food-result :data-food="food.id">
          <span class="min-w-0 break-words">{{ food.name }}</span>
          <span class="flex gap-2">
            <AppButton
              variant="secondary"
              label="Allergy"
              :aria-label="`Add ${food.name} for ${eater.name} as an allergy`"
              :disabled="offline || saving"
              data-eater-food-add-allergy
              @click="add(food, 'Allergy')"
            />
            <AppButton
              variant="secondary"
              label="Does not eat"
              :aria-label="`Add ${food.name} for ${eater.name} as a food they do not eat`"
              :disabled="offline || saving"
              data-eater-food-add-avoids
              @click="add(food, 'Avoids')"
            />
          </span>
        </li>
      </ul>
    </template>

    <AppAlert v-if="problem" tone="caution" title="Could not change the foods" data-eater-foods-problem>{{ problem }}</AppAlert>
  </section>
</template>
