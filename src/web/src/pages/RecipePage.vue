<script setup lang="ts">
import AppPanels from '@/ui/AppPanels.vue'

const panels = [
  { value: 'ingredients', label: 'Ingredients' },
  { value: 'method', label: 'Method' },
  { value: 'notes', label: 'Notes', columnLabel: 'Context' },
]
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">Recipe layout preview</h1>
    <div class="mt-2 mb-6 h-1 w-12 rounded-full bg-highlight" />
    <AppPanels :panels="panels">
      <template #ingredients><p class="text-ink-muted">Ingredients will be listed here.</p></template>
      <template #method><p class="text-ink-muted">The method will be written here.</p></template>
      <template #notes><p class="text-ink-muted">The photo, pantry fit and notes will sit here.</p></template>
    </AppPanels>
  </div>
</template>
