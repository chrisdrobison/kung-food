<script setup lang="ts">
import { useLiveConnection } from '@/features/live/useLiveConnection'
import AppShell from '@/layout/AppShell.vue'
import UpdatePrompt from '@/layout/UpdatePrompt.vue'
import AppRoot from '@/ui/AppRoot.vue'

useLiveConnection()
</script>

<template>
  <AppRoot>
    <AppShell />
    <UpdatePrompt />
  </AppRoot>
</template>
