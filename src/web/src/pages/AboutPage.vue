<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
</script>

<template>
  <main class="p-6">
    <section class="max-w-xl rounded-lg border border-line bg-surface p-6">
      <h1 class="text-2xl font-semibold">About</h1>
      <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
      <AppButton class="mt-4" label="Home" to="/" />
    </section>
  </main>
</template>
