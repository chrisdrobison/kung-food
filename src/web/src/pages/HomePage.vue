<script setup lang="ts">
import { onMounted } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import { usePingStore } from '@/features/ping/usePingStore'

const ping = usePingStore()
onMounted(() => ping.load())
</script>

<template>
  <main class="p-6">
    <section class="max-w-xl rounded-lg border border-line bg-surface p-6">
      <h1 class="text-2xl font-semibold">Kung Food</h1>
      <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
      <p data-testid="api-status" class="mt-4 text-ink-muted">
        <template v-if="ping.error">API error: {{ ping.error }}</template>
        <template v-else-if="ping.message">API says: {{ ping.message }}</template>
        <template v-else>Calling the API...</template>
      </p>
      <AppButton class="mt-4" icon="lucide:info" label="About" to="/about" />
    </section>
  </main>
</template>
