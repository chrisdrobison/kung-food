<script setup lang="ts">
import UApp from '@nuxt/ui/components/App.vue'
import { useToast } from '@nuxt/ui/composables/useToast'

const { toasts } = useToast()

// On a phone a toast sits above the tab bar and anything docked on it; on a desktop it stands left of an open side panel.
const toaster = { ui: { viewport: 'bottom-[calc(5.5rem+env(safe-area-inset-bottom)+var(--kf-dock-height,0px))] lg:right-[calc(var(--kf-panel-width,0px)+1rem)] lg:bottom-4' } }
</script>

<template>
  <UApp :toaster="toaster">
    <slot />
    <!-- Reka UI 2.11 hides its own toast announcement from screen readers (aria-hidden), so toasts are read out from here. -->
    <div v-for="live in ['assertive', 'polite'] as const" :key="live" :aria-live="live" class="sr-only" data-toast-live>
      <template v-for="toast in toasts" :key="toast.id">
        <p v-if="(toast.type === 'foreground') === (live === 'assertive')">{{ toast.title }} {{ toast.description }}</p>
      </template>
    </div>
  </UApp>
</template>
