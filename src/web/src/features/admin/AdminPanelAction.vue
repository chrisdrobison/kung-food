<script setup lang="ts">
defineProps<{ title: string; text: string }>()
</script>

<template>
  <div class="flex items-center justify-between gap-3 border-t border-line py-3">
    <div class="min-w-0">
      <h3 class="font-sans text-[0.9375rem] font-semibold">{{ title }}</h3>
      <p class="text-sm text-ink-muted">{{ text }}</p>
    </div>
    <div class="shrink-0"><slot /></div>
  </div>
</template>
