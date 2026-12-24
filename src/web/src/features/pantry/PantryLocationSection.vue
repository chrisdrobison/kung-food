<script setup lang="ts">
import type { PantryLocationDetail, PantryStockDetail, StockState } from '@/api'
import PantryStockRow from './PantryStockRow.vue'

defineProps<{
  location: PantryLocationDetail
  readState: (stock: PantryStockDetail) => StockState
  findNextState: (state: StockState) => StockState
  selectedId: string | null
  offline: boolean
}>()
const emit = defineEmits<{ open: [stockId: string]; step: [stockId: string] }>()
</script>

<template>
  <section class="min-w-0" data-pantry-location :data-location-id="location.id">
    <div class="mb-2 flex items-baseline justify-between gap-2 md:block">
      <h2 class="min-w-0 text-[1.3125rem] break-words md:text-2xl">{{ location.name }}</h2>
      <p class="shrink-0 text-sm text-ink-muted" data-pantry-location-count>{{ location.stock.length }} {{ location.stock.length === 1 ? 'item' : 'items' }}</p>
    </div>
    <ul>
      <PantryStockRow
        v-for="stock in location.stock"
        :key="stock.id"
        :stock="stock"
        :state="readState(stock)"
        :next="findNextState(readState(stock))"
        :selected="selectedId === stock.id"
        :offline="offline"
        @open="emit('open', stock.id)"
        @step="emit('step', stock.id)"
      />
    </ul>
  </section>
</template>
