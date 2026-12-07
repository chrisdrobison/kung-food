<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">Recipes</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <p class="mt-4 text-ink-muted">Recipes will be listed here.</p>
    <AppButton class="mt-4" variant="secondary" label="Preview the recipe layout" to="/recipes/layout-preview" />
  </div>
</template>
