<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { PantryLocationDetail, PantryPlacement } from '@/api'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppSelect from '@/ui/AppSelect.vue'

export interface PantryFood {
  id: string
  name: string
}

const props = defineProps<{
  foods: PantryFood[]
  locations: PantryLocationDetail[]
  /** The location a food starts in when no location stocks it; the first location when it is not one. */
  fallback?: string
}>()
const entries = defineModel<PantryPlacement[]>('entries', { default: () => [] })
const emit = defineEmits<{ choose: [locationId: string] }>()

const ticked = ref<Record<string, boolean>>({})
const where = ref<Record<string, string>>({})

const options = computed(() => props.locations.map((location) => ({ label: location.name, value: location.id })))

function startingPlace(foodId: string) {
  const stocked = props.locations.find((location) => location.stock.some((stock) => stock.foodId === foodId))
  if (stocked) return stocked.id
  const chosen = props.locations.find((location) => location.id === props.fallback)
  return (chosen ?? props.locations[0])?.id ?? ''
}

function arrange() {
  ticked.value = Object.fromEntries(props.foods.map((food) => [food.id, true]))
  where.value = Object.fromEntries(props.foods.map((food) => [food.id, startingPlace(food.id)]))
}

function choose(foodId: string, locationId: string) {
  where.value[foodId] = locationId
  emit('choose', locationId)
}

watch(() => props.foods, arrange, { immediate: true })
watch(
  [ticked, where, () => props.foods],
  () => {
    entries.value = props.foods.filter((food) => ticked.value[food.id]).map((food) => ({ foodId: food.id, locationId: where.value[food.id] ?? '' }))
  },
  { deep: true, immediate: true },
)
</script>

<template>
  <ul class="divide-y divide-line">
    <li v-for="food in foods" :key="food.id" class="space-y-2 py-2" data-pantry-put :data-food-id="food.id">
      <AppCheckbox v-model="ticked[food.id]" :label="food.name" />
      <AppSelect
        :model-value="where[food.id]"
        :label="`Location for ${food.name}`"
        :options="options"
        :disabled="!ticked[food.id]"
        @update:model-value="choose(food.id, $event)"
      />
    </li>
  </ul>
</template>
