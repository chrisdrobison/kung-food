<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
</script>

<template>
  <div class="p-6">
    <h1 class="text-title font-semibold">Kung Food</h1>
    <AppButton class="mt-4" variant="secondary" icon="lucide:info" label="About" to="/about" />
  </div>
</template>
