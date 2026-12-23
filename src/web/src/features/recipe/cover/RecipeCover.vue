<script setup lang="ts">
import { computed } from 'vue'
import { chooseCover } from './chooseCover'
import { coverDrawings, type CoverShapes } from './coverDrawings'

const props = defineProps<{ title: string }>()

const cover = computed(() => chooseCover(props.title))
const shapes = computed<CoverShapes>(() => coverDrawings[cover.value.drawing])
</script>

<template>
  <span
    class="block size-full"
    aria-hidden="true"
    :data-recipe-cover="cover.drawing"
    :style="{ backgroundColor: `var(--kf-cover-${cover.colour})`, color: `var(--kf-cover-${cover.colour}-ink)` }"
  >
    <svg class="size-full" viewBox="0 0 160 120" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round">
      <circle v-for="([cx, cy, r], at) in shapes.circles" :key="at" :cx="cx" :cy="cy" :r="r" />
      <path v-for="path in shapes.paths" :key="path" :d="path" />
    </svg>
  </span>
</template>
