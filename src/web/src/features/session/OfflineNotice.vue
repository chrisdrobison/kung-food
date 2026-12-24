<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import { useSessionStore } from './useSessionStore'

defineProps<{ message: string }>()

const session = useSessionStore()
const working = ref(false)
const notice = ref<HTMLElement | null>(null)
let pressed = false

async function retry() {
  pressed = true
  working.value = true
  await session.reload()
  working.value = false
}

onBeforeUnmount(() => {
  const focused = document.activeElement
  const lost = !focused || focused === document.body
  if (!notice.value?.contains(focused) && !(pressed && lost)) return
  const page = notice.value?.closest('[data-entry-page]')
  void nextTick(() => page?.querySelector('h1')?.focus())
})
</script>

<template>
  <div ref="notice">
    <AppAlert tone="caution" icon="lucide:wifi-off">
      <p><strong>You are offline.</strong> {{ message }}</p>
      <AppButton class="mt-2" variant="secondary" small label="Try again" :loading="working" @click="retry" />
    </AppAlert>
  </div>
</template>
