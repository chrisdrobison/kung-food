<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { FoundFoodDetail, PantryLocationDetail, PantryPlacement } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppSelect from '@/ui/AppSelect.vue'
import PantryFoodSearch from './PantryFoodSearch.vue'

export interface PantryFood {
  id: string
  name: string
}

const props = defineProps<{
  foods: PantryFood[]
  locations: PantryLocationDetail[]
  /** The location a food starts in when no location stocks it; the first location when it is not one. */
  fallback?: string
  /** Offers to change a food to another; the parent puts the new one in the old one's place. */
  changeable?: boolean
  /** The foods are not ticked: each is put in, so its name is plain text. */
  plain?: boolean
  /** A muted line under a food's name, by food id. */
  notes?: Record<string, string | null | undefined>
}>()
const entries = defineModel<PantryPlacement[]>('entries', { default: () => [] })
const emit = defineEmits<{ choose: [locationId: string]; change: [foodId: string, to: FoundFoodDetail] }>()

const ticked = ref<Record<string, boolean>>({})
const where = ref<Record<string, string>>({})
const changing = ref<string | null>(null)

const options = computed(() => props.locations.map((location) => ({ label: location.name, value: location.id })))

const findStockedLocationId = (foodId: string) => props.locations.find((location) => location.stock.some((stock) => stock.foodId === foodId))?.id

function getStartingPlace(foodId: string) {
  const stocked = findStockedLocationId(foodId)
  if (stocked) return stocked
  const chosen = props.locations.find((location) => location.id === props.fallback)
  return (chosen ?? props.locations[0])?.id ?? ''
}

function arrange() {
  ticked.value = Object.fromEntries(props.foods.map((food) => [food.id, ticked.value[food.id] ?? true]))
  where.value = Object.fromEntries(props.foods.map((food) => [food.id, where.value[food.id] ?? getStartingPlace(food.id)]))
}

function choose(foodId: string, locationId: string) {
  where.value[foodId] = locationId
  emit('choose', locationId)
}

function change(foodId: string, to: FoundFoodDetail) {
  where.value[to.id] = findStockedLocationId(to.id) ?? where.value[foodId] ?? getStartingPlace(to.id)
  ticked.value[to.id] = true
  changing.value = null
  emit('change', foodId, to)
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
      <div class="flex items-center justify-between gap-2">
        <div v-if="plain" class="min-w-0">
          <p class="break-words" data-pantry-food-name>{{ food.name }}</p>
          <p v-if="notes?.[food.id]" class="text-sm break-words text-ink-muted" data-pantry-food-note>{{ notes[food.id] }}</p>
        </div>
        <AppCheckbox v-else v-model="ticked[food.id]" :label="food.name" />
        <AppButton
          v-if="changeable"
          variant="quiet"
          :label="changing === food.id ? 'Keep' : 'Change'"
          :aria-label="changing === food.id ? `Keep ${food.name}` : `Change ${food.name}`"
          data-pantry-change-food
          @click="changing = changing === food.id ? null : food.id"
        />
      </div>
      <PantryFoodSearch
        v-if="changing === food.id"
        :label="`Change ${food.name} to`"
        action="Use"
        :action-for="(name) => `Use ${name} instead of ${food.name}`"
        :held="foods.map((held) => held.id)"
        @choose="change(food.id, $event)"
      />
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
