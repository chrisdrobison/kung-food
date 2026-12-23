<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { isArrow, moveCorner, moveFrame, stepCorner, wholeFrame, type Corner, type Frame, type Turns } from './crop'
import { decodePhoto, drawPreview, encodeCrop } from './photoCanvas'

const open = defineModel<boolean>('open', { default: false })
const props = defineProps<{ file: File }>()
const emit = defineEmits<{ use: [file: File] }>()

const photo = ref<ImageBitmap | null>(null)
const unreadable = ref(false)
const failed = ref(false)
useErrorToast(() => (failed.value ? 'This browser could not make the cropped photo. Try again.' : null))
const saving = ref(false)
const turns = ref<Turns>(0)
const frame = ref<Frame>({ ...wholeFrame })
const canvas = ref<HTMLCanvasElement | null>(null)
const stage = ref<HTMLElement | null>(null)

const corners: { corner: Corner; name: string; x: 'left' | 'right'; y: 'top' | 'bottom' }[] = [
  { corner: 'top-left', name: 'Top left corner', x: 'left', y: 'top' },
  { corner: 'top-right', name: 'Top right corner', x: 'right', y: 'top' },
  { corner: 'bottom-left', name: 'Bottom left corner', x: 'left', y: 'bottom' },
  { corner: 'bottom-right', name: 'Bottom right corner', x: 'right', y: 'bottom' },
]

const formatPercent = (fraction: number) => `${fraction * 100}%`
const frameStyle = computed(() => ({
  left: formatPercent(frame.value.left),
  top: formatPercent(frame.value.top),
  width: formatPercent(frame.value.right - frame.value.left),
  height: formatPercent(frame.value.bottom - frame.value.top),
}))
const buildHandleStyle = (c: (typeof corners)[number]) => ({ left: formatPercent(frame.value[c.x]), top: formatPercent(frame.value[c.y]) })

function release() {
  photo.value?.close()
  photo.value = null
}

function reset() {
  turns.value = 0
  frame.value = { ...wholeFrame }
}

watch(
  () => [open.value, props.file] as const,
  async ([isOpen, file]) => {
    release()
    unreadable.value = false
    failed.value = false
    reset()
    if (!isOpen) return
    try {
      const decoded = await decodePhoto(file)
      if (!open.value || props.file !== file) return decoded.close()
      photo.value = decoded
    } catch {
      unreadable.value = true
    }
  },
  { immediate: true },
)

watch([photo, turns], async () => {
  await nextTick()
  if (photo.value && canvas.value) drawPreview(canvas.value, photo.value, turns.value)
})

function rotatePhoto(by: 1 | -1) {
  turns.value = ((turns.value + by + 4) % 4) as Turns
  frame.value = { ...wholeFrame }
}

type Drag = { x: number; y: number; start: Frame; width: number; height: number; corner: Corner | null }
let drag: Drag | null = null

function startDrag(event: PointerEvent, corner: Corner | null) {
  const box = stage.value!.getBoundingClientRect()
  drag = { x: event.clientX, y: event.clientY, start: frame.value, width: box.width, height: box.height, corner }
  ;(event.currentTarget as HTMLElement).setPointerCapture(event.pointerId)
}

function onDrag(event: PointerEvent) {
  if (!drag) return
  const dx = (event.clientX - drag.x) / drag.width
  const dy = (event.clientY - drag.y) / drag.height
  frame.value = drag.corner ? moveCorner(drag.start, drag.corner, dx, dy) : moveFrame(drag.start, dx, dy)
}

function endDrag(event: PointerEvent) {
  drag = null
  const target = event.currentTarget as HTMLElement
  if (target.hasPointerCapture(event.pointerId)) target.releasePointerCapture(event.pointerId)
}

function onCornerKeydown(event: KeyboardEvent, corner: Corner) {
  if (!isArrow(event.key)) return
  event.preventDefault()
  frame.value = stepCorner(frame.value, corner, event.key, event.shiftKey)
}

async function saveCroppedPhoto() {
  if (!photo.value) return
  saving.value = true
  failed.value = false
  try {
    emit('use', await encodeCrop(photo.value, turns.value, frame.value, props.file.name))
    open.value = false
  } catch {
    failed.value = true
  } finally {
    saving.value = false
  }
}

onBeforeUnmount(release)
</script>

<template>
  <AppSidePanel v-model:open="open" title="Crop and rotate">
    <div class="space-y-4" data-photo-crop>
      <AppAlert v-if="unreadable" data-photo-crop-unreadable>This browser cannot open that photo to crop it. It will be sent as it is.</AppAlert>
      <template v-else>
        <div class="flex justify-center p-6">
          <div v-if="photo" ref="stage" class="relative inline-block max-w-full touch-none select-none">
            <canvas ref="canvas" class="block h-auto max-h-[50vh] w-auto max-w-full bg-sunken" role="img" aria-label="The photo to crop" />
            <div class="pointer-events-none absolute inset-0 overflow-hidden" aria-hidden="true">
              <div class="absolute outline outline-2 outline-white" :style="{ ...frameStyle, boxShadow: '0 0 0 9999px rgb(0 0 0 / 0.5)' }" />
            </div>
            <div
              class="absolute cursor-move touch-none"
              :style="frameStyle"
              data-crop-frame
              @pointerdown="startDrag($event, null)"
              @pointermove="onDrag"
              @pointerup="endDrag"
              @pointercancel="endDrag"
            />
            <button
              v-for="c in corners"
              :key="c.corner"
              type="button"
              class="absolute flex size-11 -translate-x-1/2 -translate-y-1/2 cursor-pointer touch-none items-center justify-center rounded-full focus-visible:outline-2 focus-visible:outline-primary"
              :style="buildHandleStyle(c)"
              :aria-label="c.name"
              :data-crop-corner="c.corner"
              @pointerdown.prevent="startDrag($event, c.corner)"
              @pointermove="onDrag"
              @pointerup="endDrag"
              @pointercancel="endDrag"
              @keydown="onCornerKeydown($event, c.corner)"
            >
              <span class="size-4 rounded-full border-2 border-white bg-primary shadow" />
            </button>
          </div>
        </div>
        <div class="flex flex-wrap gap-2">
          <AppButton variant="secondary" label="Rotate left" :disabled="!photo" @click="rotatePhoto(-1)" />
          <AppButton variant="secondary" label="Rotate right" :disabled="!photo" @click="rotatePhoto(1)" />
          <AppButton variant="quiet" label="Reset" :disabled="!photo" @click="reset" />
        </div>
      </template>
      <div class="flex flex-wrap justify-end gap-2">
        <AppButton variant="quiet" label="Cancel" @click="open = false" />
        <AppButton v-if="!unreadable" label="Use photo" :disabled="!photo" :loading="saving" @click="saveCroppedPhoto" />
      </div>
    </div>
  </AppSidePanel>
</template>
