<script setup lang="ts">
import { onMounted } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import { usePingStore } from '@/features/ping/usePingStore'

const ping = usePingStore()
onMounted(() => ping.load())
</script>

<template>
  <main class="p-6">
    <h1 class="text-2xl font-semibold">Kung Food</h1>
    <p data-testid="api-status">
      <template v-if="ping.error">API error: {{ ping.error }}</template>
      <template v-else-if="ping.message">API says: {{ ping.message }}</template>
      <template v-else>Calling the API...</template>
    </p>
    <AppButton label="About" to="/about" />
  </main>
</template>
