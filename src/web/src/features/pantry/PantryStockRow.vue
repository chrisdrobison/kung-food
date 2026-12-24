<script setup lang="ts">
import type { PantryStockDetail, StockState } from '@/api'

defineProps<{
  stock: PantryStockDetail
  /** The state shown, which may not be saved yet. */
  state: StockState
  next: StockState
  /** The item's panel is open. */
  selected: boolean
  offline: boolean
}>()
const emit = defineEmits<{ open: []; step: [] }>()

const tones: Record<StockState, string> = {
  Have: 'text-ink-muted',
  Low: 'rounded-[7px] bg-tone-caution px-2.5 py-1 text-tone-caution-ink',
  Out: 'rounded-[7px] bg-tone-bad px-2.5 py-1 text-tone-bad-ink',
}
</script>

<template>
  <li
    class="flex items-center gap-2 border-t border-line"
    :class="selected ? '-mx-2.5 rounded-xl bg-accent-soft px-2.5' : ''"
    data-pantry-stock
    :data-stock-id="stock.id"
    :data-food-id="stock.foodId ?? undefined"
    :data-own-item="stock.foodId ? undefined : ''"
    :data-state="state"
    :data-selected="selected || undefined"
  >
    <button type="button" class="min-h-12 min-w-0 flex-1 py-1 text-left leading-tight" data-pantry-open @click="emit('open')">
      <span class="[overflow-wrap:anywhere]" data-pantry-stock-name>{{ stock.name }}</span>
    </button>
    <button
      type="button"
      class="kf-hit inline-flex min-h-11 min-w-13 shrink-0 items-center justify-end text-sm font-semibold disabled:opacity-60"
      :aria-label="`${stock.name}: ${state}, change to ${next}`"
      :disabled="offline"
      data-pantry-state
      @click="emit('step')"
    >
      <span :class="tones[state]">{{ state }}</span>
    </button>
  </li>
</template>
