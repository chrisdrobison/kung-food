<script setup lang="ts">
import { useRegisterSW } from 'virtual:pwa-register/vue'
import AppButton from '@/ui/AppButton.vue'

const { needRefresh, updateServiceWorker } = useRegisterSW()
</script>

<template>
  <div
    v-if="needRefresh"
    role="status"
    class="fixed inset-x-3 bottom-[calc(5.5rem+env(safe-area-inset-bottom)+var(--kf-dock-height,0px))] z-20 flex flex-wrap items-center gap-3 rounded-lg border border-line bg-surface p-3 shadow-lg lg:inset-x-auto lg:right-6 lg:bottom-6 lg:w-96"
  >
    <p class="min-w-0 flex-1 basis-40">A new version is ready.</p>
    <AppButton variant="quiet" label="Later" @click="needRefresh = false" />
    <AppButton label="Update" @click="updateServiceWorker(true)" />
  </div>
</template>
