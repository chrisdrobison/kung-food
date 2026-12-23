<script setup lang="ts">
import { computed, ref } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { canNameItem, getFoodKey, type PantryFood } from './pantryFoods'
import { useFoodSearch } from './useFoodSearch'

const props = withDefaults(
  defineProps<{
    label: string
    /** What choosing a food does, on its button. */
    action: string
    actionFor: (name: string) => string
    /** The keys of the rows left out: food ids, and own items as `getFoodKey` gives them. */
    held: string[]
    start?: string
    /** Offers the typed words as an own item when no food is exactly them. */
    ownWords?: boolean
  }>(),
  { start: '' },
)
const emit = defineEmits<{ choose: [food: PantryFood] }>()

const text = ref(props.start)
const { found, searching, problem, isCurrent } = useFoodSearch(text)

const foods = computed(() => (found.value ?? []).filter((food) => !props.held.includes(food.id)))
const words = computed(() => {
  const name = text.value.trim()
  const offered = props.ownWords && isCurrent.value && canNameItem(name) && !found.value?.some((food) => food.exact)
  return offered && !props.held.includes(getFoodKey({ name })) ? name : null
})
const choices = computed((): { key: string; food: PantryFood; shown: string; typed: boolean }[] => [
  ...foods.value.map((food) => ({ key: food.id, food: { id: food.id, name: food.name }, shown: food.name, typed: false })),
  ...(words.value ? [{ key: 'typed', food: { name: words.value }, shown: `“${words.value}”`, typed: true }] : []),
])
</script>

<template>
  <div class="space-y-2" data-pantry-add-food-form>
    <AppSearchField v-model="text" :label="label" :maxlength="100" clear-label="Clear the food search" @clear="text = ''" />
    <p v-if="searching && choices.length === 0" class="text-ink-muted">Looking for foods…</p>
    <p v-else-if="!searching && found && choices.length === 0" class="text-ink-muted" data-pantry-food-nothing>
      {{ found.length === 0 ? 'No food by that name.' : 'Already here.' }}
    </p>
    <ul v-if="choices.length > 0" class="divide-y divide-line" data-pantry-food-results>
      <li v-for="choice in choices" :key="choice.key" class="flex items-center justify-between gap-2 py-1" data-pantry-food-result :data-food-id="choice.food.id" :data-pantry-typed="choice.typed ? '' : undefined">
        <span class="min-w-0 break-words">{{ choice.shown }}<span v-if="choice.typed" class="ml-2 text-sm text-ink-muted">Your own item</span></span>
        <AppButton variant="secondary" :label="action" :aria-label="actionFor(choice.food.name)" data-pantry-add-food @click="emit('choose', choice.food)" />
      </li>
    </ul>
    <AppAlert v-if="problem" tone="caution">{{ problem }}</AppAlert>
  </div>
</template>
