<script setup lang="ts">
import AppIcon from '@/ui/AppIcon.vue'

defineProps<{ part: string; text: string }>()
</script>

<template>
  <p class="flex items-start gap-2 text-sm font-medium text-ink" :data-ai-mark="part">
    <AppIcon name="lucide:sparkles" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
    <span>{{ text }}</span>
  </p>
</template>
