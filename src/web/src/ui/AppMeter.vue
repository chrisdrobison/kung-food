<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{
  used: number
  limit: number
  /** How the server judges the use against the limit. */
  use: 'fine' | 'close' | 'reached'
}>()

const share = computed(() => (props.limit > 0 ? Math.min(Math.max(props.used / props.limit, 0), 1) * 100 : 0))
const fill = { fine: 'bg-(--kf-meter)', close: 'bg-(--kf-meter-close)', reached: 'bg-tone-bad-ink' }
</script>

<template>
  <span aria-hidden="true" class="block h-1 w-full overflow-hidden rounded-full bg-(--kf-meter-track)" data-meter :data-use="use">
    <span class="block h-full rounded-full" :class="[fill[use], used > 0 ? 'min-w-1' : '']" :style="{ width: `${share}%` }" />
  </span>
</template>
