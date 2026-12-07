<script setup lang="ts">
import { useRoute } from 'vue-router'

const route = useRoute()
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">{{ route.meta.title }}</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <p class="mt-4 text-ink-muted">{{ route.meta.description }}</p>
  </div>
</template>
