<script setup lang="ts">
defineProps<{ step: number; total: number }>()
</script>

<template>
  <div
    role="progressbar"
    aria-label="Progress through the steps"
    :aria-valuemin="1"
    :aria-valuemax="total"
    :aria-valuenow="step"
    :aria-valuetext="`Step ${step} of ${total}`"
    class="flex min-w-0"
    :class="total > 12 ? 'gap-0.5' : 'gap-[0.3125rem]'"
  >
    <span v-for="number in total" :key="number" class="h-1.5 min-w-0 flex-1 rounded-full" :class="number <= step ? 'bg-primary' : 'bg-edge'" :data-reached="number <= step ? '' : undefined" />
  </div>
</template>
