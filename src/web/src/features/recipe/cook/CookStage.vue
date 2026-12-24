<script setup lang="ts">
import { ref, watch } from 'vue'
import { getSwipeDirection } from './cookSteps'

const props = defineProps<{
  /** What the stage shows; a change starts it at the top, sliding in when motion is wanted. */
  content: string | number
  animated: boolean
}>()
const emit = defineEmits<{ swipe: [direction: 1 | -1] }>()

const area = ref<HTMLElement | null>(null)
watch(
  () => props.content,
  () => area.value?.scrollTo?.({ top: 0 }),
  { flush: 'post' },
)

let touchStart: { x: number; y: number } | null = null
const startSwipe = (event: TouchEvent) => {
  const touch = event.touches[0]
  touchStart = touch && event.touches.length === 1 ? { x: touch.clientX, y: touch.clientY } : null
}
function finishSwipe(event: TouchEvent) {
  const touch = event.changedTouches[0]
  if (!touchStart || !touch) return
  const direction = getSwipeDirection(touch.clientX - touchStart.x, touch.clientY - touchStart.y)
  touchStart = null
  if (direction) emit('swipe', direction)
}
</script>

<template>
  <div
    ref="area"
    class="min-h-0 flex-1 overflow-y-auto pr-[max(1.25rem,env(safe-area-inset-right))] pl-[max(1.25rem,env(safe-area-inset-left))]"
    data-cook-step-area
    @touchstart.passive="startSwipe"
    @touchend.passive="finishSwipe"
    @touchcancel.passive="touchStart = null"
  >
    <div :key="content" class="mx-auto flex min-h-full w-full max-w-[48.75rem] flex-col py-4 lg:justify-center lg:py-6" :class="{ 'kf-cook-in': animated }">
      <slot />
    </div>
  </div>
  <div class="mx-auto w-full max-w-[51.25rem] pr-[max(1rem,env(safe-area-inset-right))] pl-[max(1rem,env(safe-area-inset-left))] lg:px-5">
    <slot name="timers" />
    <footer class="pt-2 pb-[max(1rem,env(safe-area-inset-bottom))] lg:pb-7"><slot name="foot" /></footer>
  </div>
</template>
