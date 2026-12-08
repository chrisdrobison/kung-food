<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
</script>

<template>
  <div class="p-6">
    <section class="max-w-xl rounded-lg border border-line bg-surface p-6">
      <h1 class="text-2xl font-semibold">Kung Food</h1>
      <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
      <AppButton class="mt-4" icon="lucide:info" label="About" to="/about" />
    </section>
  </div>
</template>
