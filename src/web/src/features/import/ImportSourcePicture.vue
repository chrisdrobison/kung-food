<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import { findPressZoom, keepPointInPlace, zoomIn, zoomOut, type Zoom } from './zoomPicture'

/** One picture a draft was read from, zoomable inside its own frame. It asks for nothing until it has an address. */
const props = defineProps<{ src?: string; label: string; unavailable?: boolean }>()
const emit = defineEmits<{ settled: []; retry: [] }>()

const root = ref<HTMLElement | null>(null)
const frame = ref<HTMLElement | null>(null)
const picture = ref<HTMLImageElement | null>(null)
const outcome = ref<'loading' | 'loaded' | 'failed'>('loading')
const zoom = ref<Zoom>(1)
const shape = ref<string>()
const state = computed(() => (props.unavailable ? 'failed' : outcome.value))

function showLoaded(event: Event) {
  const { naturalWidth, naturalHeight } = event.currentTarget as HTMLImageElement
  if (naturalWidth && naturalHeight) shape.value = `${naturalWidth} / ${naturalHeight}`
  outcome.value = 'loaded'
  emit('settled')
}

function showFailed() {
  outcome.value = 'failed'
  emit('settled')
}

/** Asks for the picture again, keeping focus here when the button goes away. */
function tryAgain() {
  root.value?.focus()
  outcome.value = 'loading'
  emit('retry')
}

/** The middle of the part of the frame the picture covers. */
function findMiddle() {
  const box = frame.value!
  return { x: box.clientWidth / 2, y: Math.min(box.clientHeight, picture.value!.offsetHeight) / 2 }
}

async function zoomTo(next: Zoom, spot?: { x: number; y: number }) {
  const box = frame.value!
  const width = picture.value!.offsetWidth
  const scroll = { left: box.scrollLeft, top: box.scrollTop }
  const before = spot ?? findMiddle()
  zoom.value = next
  await nextTick()
  const ratio = picture.value!.offsetWidth / width
  const { left, top } = keepPointInPlace(scroll, before, spot ?? findMiddle(), ratio)
  box.scrollLeft = left
  box.scrollTop = top
}

/** Zooms by a button, handing focus to the other button when this one has no further step. */
async function pressZoomButton(direction: 'in' | 'out') {
  const focused = root.value!.querySelector(`[data-zoom="${direction}"]`) === document.activeElement
  await zoomTo(direction === 'in' ? zoomIn(zoom.value) : zoomOut(zoom.value))
  if (focused && zoom.value === (direction === 'in' ? 4 : 1))
    root.value?.querySelector<HTMLElement>(`[data-zoom="${direction === 'in' ? 'out' : 'in'}"]`)?.focus()
}

function zoomOnSpot(event: MouseEvent) {
  const box = frame.value!
  const edge = box.getBoundingClientRect()
  void zoomTo(findPressZoom(zoom.value), { x: event.clientX - edge.left - box.clientLeft, y: event.clientY - edge.top - box.clientTop })
}
</script>

<template>
  <div ref="root" role="group" tabindex="-1" :aria-label="label" class="@container outline-none">
    <div v-show="state === 'loaded'">
      <div class="flex justify-end gap-2 pb-2">
        <AppIconButton variant="secondary" icon="lucide:zoom-out" label="Zoom out" :disabled="zoom === 1" data-zoom="out" @click="pressZoomButton('out')" />
        <AppIconButton variant="secondary" icon="lucide:zoom-in" label="Zoom in" :disabled="zoom === 4" data-zoom="in" @click="pressZoomButton('in')" />
      </div>
      <div
        ref="frame"
        role="region"
        tabindex="0"
        :aria-label="label"
        class="max-h-[70dvh] w-full overflow-auto rounded-md bg-sunken"
        :class="{ 'min-h-[min(20rem,70dvh)]': zoom > 1 }"
        :style="{ aspectRatio: shape }"
      >
        <img
          v-if="src && state !== 'failed'"
          ref="picture"
          :src="src"
          :alt="label"
          draggable="false"
          class="block max-w-none"
          :class="[zoom === 1 ? 'w-full' : 'w-[calc(var(--kf-zoom)*100cqw)]', zoom === 4 ? 'cursor-zoom-out' : 'cursor-zoom-in']"
          :style="{ '--kf-zoom': zoom }"
          @load="showLoaded"
          @error="showFailed"
          @click="zoomOnSpot"
        />
      </div>
    </div>
    <div v-if="state !== 'loaded'" role="status" class="flex aspect-4/3 w-full flex-col items-center justify-center gap-3 rounded-md bg-sunken p-4 text-center text-ink-muted">
      <template v-if="state === 'loading'">Opening the photo…</template>
      <template v-else>
        <p>The photo could not be shown.</p>
        <AppButton variant="secondary" label="Try again" @click="tryAgain" />
      </template>
    </div>
  </div>
</template>
