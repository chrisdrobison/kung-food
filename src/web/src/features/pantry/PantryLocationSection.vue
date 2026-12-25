<script setup lang="ts">
import type { PantryLocationDetail, PantryStockDetail, StockState } from '@/api'
import AppLongRows from '@/ui/AppLongRows.vue'
import PantryStockRow from './PantryStockRow.vue'

defineProps<{
  location: PantryLocationDetail
  readState: (stock: PantryStockDetail) => StockState
  findNextState: (state: StockState) => StockState
  selectedId: string | null
  offline: boolean
  /** The item a panel was last open on, whose row is always drawn. */
  keep: string | null
  /** How many of the page's first rows are this location's. */
  drawnFirst: number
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
      <AppLongRows v-slot="{ item: stock }" :items="location.stock" :label="(stock) => stock.name" :first="drawnFirst" :keep="keep" remember="pantry">
        <PantryStockRow
          :stock="stock"
          :state="readState(stock)"
          :next="findNextState(readState(stock))"
          :selected="selectedId === stock.id"
          :offline="offline"
          @open="emit('open', stock.id)"
          @step="emit('step', stock.id)"
        />
      </AppLongRows>
    </ul>
  </section>
</template>
