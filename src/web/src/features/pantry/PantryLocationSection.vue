<script setup lang="ts">
import type { KnownFoodDetail, PantryAmount, PantryLocationDetail, StockState } from '@/api'
import PantryFoodSearch from './PantryFoodSearch.vue'
import PantryStockRow from './PantryStockRow.vue'

defineProps<{ location: PantryLocationDetail; locked: boolean }>()
const emit = defineEmits<{
  add: [food: KnownFoodDetail]
  state: [stockId: string, state: StockState]
  amount: [stockId: string, amount: PantryAmount | null]
  remove: [stockId: string]
}>()
</script>

<template>
  <section class="space-y-2" data-pantry-location :data-location-id="location.id">
    <h2 class="text-lg font-semibold">{{ location.name }}</h2>
    <p v-if="location.stock.length === 0" class="text-ink-muted" data-pantry-empty>Nothing here yet.</p>
    <ul v-else class="divide-y divide-line">
      <PantryStockRow
        v-for="stock in location.stock"
        :key="stock.id"
        :stock="stock"
        :locked="locked"
        @state="(state) => emit('state', stock.id, state)"
        @amount="(amount) => emit('amount', stock.id, amount)"
        @remove="emit('remove', stock.id)"
      />
    </ul>
    <PantryFoodSearch
      :label="`Add a food to ${location.name}`"
      action="Add"
      :action-for="(name) => `Add ${name} to ${location.name}`"
      :held="location.stock.map((stock) => stock.foodId)"
      :locked="locked"
      @choose="(food) => emit('add', food)"
    />
  </section>
</template>
