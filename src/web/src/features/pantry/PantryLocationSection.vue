<script setup lang="ts">
import type { PantryAmount, PantryLocationDetail, StockState } from '@/api'
import { isSameStock } from './pantryFoods'
import PantryStockRow from './PantryStockRow.vue'

defineProps<{ location: PantryLocationDetail; others: PantryLocationDetail[]; locked: boolean; offline: boolean }>()
const emit = defineEmits<{
  state: [stockId: string, state: StockState]
  amount: [stockId: string, amount: PantryAmount | null]
  useBy: [stockId: string, useBy: string | null]
  move: [stockId: string, locationId: string]
  link: [stockId: string, foodId: string, done: () => void]
  remove: [stockId: string]
}>()
</script>

<template>
  <section class="min-w-0" data-pantry-location :data-location-id="location.id">
    <h2 class="text-lg font-semibold">{{ location.name }}</h2>
    <ul class="divide-y divide-line">
      <PantryStockRow
        v-for="stock in location.stock"
        :key="stock.id"
        :stock="stock"
        :location-name="location.name"
        :move-targets="others.filter((other) => !other.stock.some((held) => isSameStock(held, stock)))"
        :held="location.stock.flatMap((held) => held.foodId ?? [])"
        :locked="locked"
        :offline="offline"
        @state="(state) => emit('state', stock.id, state)"
        @amount="(amount) => emit('amount', stock.id, amount)"
        @use-by="(useBy) => emit('useBy', stock.id, useBy)"
        @move="(locationId) => emit('move', stock.id, locationId)"
        @link="(foodId, done) => emit('link', stock.id, foodId, done)"
        @remove="emit('remove', stock.id)"
      />
    </ul>
  </section>
</template>
