<script setup lang="ts">
import AppButton from './AppButton.vue'

defineProps<{ kind: string }>()
</script>

<template>
  <AppButton variant="quiet" small icon="lucide:grip-vertical" class="cursor-grab touch-none" :data-sort-handle="kind" />
</template>
