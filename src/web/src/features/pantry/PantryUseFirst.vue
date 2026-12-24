<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import type { Tile } from './pantryTiles'

const props = defineProps<{ tiles: Tile[]; selectedId: string | null }>()
const emit = defineEmits<{ open: [stockId: string] }>()

const shownFirst = 3
const all = ref(false)
const shown = computed(() => (all.value ? props.tiles : props.tiles.slice(0, shownFirst)))
const more = computed(() => props.tiles.length - shown.value.length)

const tones = { bad: 'bg-tone-bad text-tone-bad-ink', caution: 'bg-tone-caution text-tone-caution-ink', muted: 'bg-tint text-ink-muted' }
</script>

<template>
  <section v-if="tiles.length > 0" data-pantry-use-first>
    <h2 class="sr-only md:not-sr-only md:mb-3 md:text-[1.375rem]">Use these first</h2>
    <ul class="grid grid-cols-3 gap-2 md:gap-3.5">
      <li v-for="tile in shown" :key="tile.id" class="flex min-w-0">
        <button
          type="button"
          class="min-w-0 flex-1 rounded-[14px] px-3 py-2.5 text-left text-[0.8125rem] font-semibold [overflow-wrap:anywhere] md:px-4.5 md:py-3.5 md:text-sm"
          :class="[tones[tile.tone], selectedId === tile.id ? 'outline-2 outline-offset-2 outline-primary' : '']"
          data-pantry-tile
          :data-stock-id="tile.id"
          :data-tone="tile.tone"
          :data-selected="selectedId === tile.id || undefined"
          @click="emit('open', tile.id)"
        >
          <span class="block" data-pantry-tile-words>{{ tile.words }}</span>
          <span class="mt-0.5 block font-heading text-[1.0625rem] leading-tight font-bold text-ink md:text-xl" data-pantry-tile-name>{{ tile.name }}</span>
        </button>
      </li>
    </ul>
    <AppButton v-if="more > 0" class="mt-1" variant="quiet" :label="`${more} more`" data-pantry-more-tiles @click="all = true" />
  </section>
</template>
