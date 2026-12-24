<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { PantryLocationDetail, PantryPlacement } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppSelect from '@/ui/AppSelect.vue'
import PantryFoodSearch from './PantryFoodSearch.vue'
import { getFoodKey, isSameStock, type PantryFood } from './pantryFoods'

const props = defineProps<{
  foods: PantryFood[]
  locations: PantryLocationDetail[]
  /** The location a food starts in when no location stocks it; the first location when it is not one. */
  fallback?: string
  /** Offers to change a food to another; the parent puts the new one in the old one's place. */
  changeable?: boolean
  /** The foods are not ticked: each is put in, so its name is plain text. */
  plain?: boolean
  /** Each location stands right of its food's name. */
  inline?: boolean
  /** A muted line under a food's name, by food id; an own item no location stocks says it is new. */
  notes?: Record<string, string | null | undefined>
}>()
const entries = defineModel<PantryPlacement[]>('entries', { default: () => [] })
const emit = defineEmits<{ choose: [locationId: string]; change: [key: string, to: PantryFood] }>()

const ticked = ref<Record<string, boolean>>({})
const where = ref<Record<string, string>>({})
const changing = ref<string | null>(null)

const options = computed(() => props.locations.map((location) => ({ label: location.name, value: location.id })))

const findStockedLocationId = (food: PantryFood) =>
  props.locations.find((location) => location.stock.some((stock) => isSameStock(stock, { foodId: food.id, name: food.name })))?.id

function getStartingPlace(food: PantryFood) {
  const stocked = findStockedLocationId(food)
  if (stocked) return stocked
  const chosen = props.locations.find((location) => location.id === props.fallback)
  return (chosen ?? props.locations[0])?.id ?? ''
}

function arrange() {
  ticked.value = Object.fromEntries(props.foods.map((food) => [getFoodKey(food), ticked.value[getFoodKey(food)] ?? !food.unticked]))
  where.value = Object.fromEntries(props.foods.map((food) => [getFoodKey(food), where.value[getFoodKey(food)] ?? getStartingPlace(food)]))
}

function choose(key: string, locationId: string) {
  where.value[key] = locationId
  emit('choose', locationId)
}

function change(food: PantryFood, to: PantryFood) {
  const key = getFoodKey(food)
  const next = getFoodKey(to)
  where.value[next] = findStockedLocationId(to) ?? where.value[key] ?? getStartingPlace(to)
  ticked.value[next] = true
  changing.value = null
  emit('change', key, to)
}

function toPlacement(food: PantryFood): PantryPlacement {
  const locationId = where.value[getFoodKey(food)] ?? ''
  return food.id ? { foodId: food.id, locationId } : { name: food.name, locationId }
}

function getNote(food: PantryFood) {
  if (food.id) return props.notes?.[food.id]
  return findStockedLocationId(food) ? null : 'New item'
}

watch(() => props.foods, arrange, { immediate: true })
watch(
  [ticked, where, () => props.foods],
  () => {
    entries.value = props.foods.filter((food) => ticked.value[getFoodKey(food)]).map(toPlacement)
  },
  { deep: true, immediate: true },
)
</script>

<template>
  <ul class="divide-y divide-line">
    <li v-for="food in foods" :key="getFoodKey(food)" :class="inline ? 'flex min-h-15 items-center gap-2.5 py-1.5' : 'space-y-2 py-2'" data-pantry-put :data-food-id="food.id" :data-own-item="food.id ? undefined : ''">
      <div class="flex items-center justify-between gap-2" :class="inline ? 'min-w-0 flex-1' : ''">
        <div class="min-w-0">
          <p v-if="plain" class="break-words" data-pantry-food-name>{{ food.name }}</p>
          <AppCheckbox v-else v-model="ticked[getFoodKey(food)]" :label="food.name" />
          <p v-if="getNote(food)" :class="['text-sm break-words text-ink-muted', plain ? '' : 'pl-[calc(var(--kf-check)+0.5rem)]']" data-pantry-food-note>{{ getNote(food) }}</p>
        </div>
        <AppButton
          v-if="changeable"
          variant="quiet"
          :label="changing === getFoodKey(food) ? 'Keep' : 'Change'"
          :aria-label="changing === getFoodKey(food) ? `Keep ${food.name}` : `Change ${food.name}`"
          data-pantry-change-food
          @click="changing = changing === getFoodKey(food) ? null : getFoodKey(food)"
        />
      </div>
      <PantryFoodSearch
        v-if="changing === getFoodKey(food)"
        :label="`Change ${food.name} to`"
        action="Use"
        :action-for="(name) => `Use ${name} instead of ${food.name}`"
        :held="foods.map(getFoodKey)"
        own-words
        :start="food.id ? '' : food.name"
        @choose="change(food, $event)"
      />
      <AppSelect
        :class="inline ? 'max-w-[45%] shrink-0' : ''"
        :hide-label="inline"
        :model-value="where[getFoodKey(food)]"
        :label="`Location for ${food.name}`"
        :options="options"
        :disabled="!ticked[getFoodKey(food)]"
        @update:model-value="choose(getFoodKey(food), $event)"
      />
    </li>
  </ul>
</template>
