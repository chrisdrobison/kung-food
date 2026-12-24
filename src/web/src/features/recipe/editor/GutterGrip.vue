<script setup lang="ts">
import AppDragHandle from '@/ui/AppDragHandle.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'

defineProps<{ kind: string; label: string }>()

const coarse = useMediaQuery('(pointer: coarse)')
</script>

<template>
  <!-- A touch screen drags an open item by the grip in its tools instead. -->
  <span v-if="!coarse" class="absolute top-2 -left-6 opacity-0 group-focus-within/item:opacity-100 group-hover/item:opacity-100">
    <AppDragHandle :kind="kind" :aria-label="label" class="min-w-6! px-0!" />
  </span>
</template>
