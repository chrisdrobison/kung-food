<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

const model = defineModel<File | null>({ default: null })

defineProps<{
  label: string
  accept?: string
  /** Opens the camera on a phone: which one to use. */
  capture?: 'environment' | 'user'
  hint?: string
  error?: string
  name?: string
  disabled?: boolean
  /** A quiet button-sized label in place of the wide file box; the file input stays the control. */
  compact?: boolean
  /** With `compact`, for a row that shows the file's name itself: the label is outlined like a secondary button and the name is not drawn. */
  inRow?: boolean
  /** With `compact`: an icon before the label. */
  icon?: AppIconName
  /** With `compact`: drawn as the main button. */
  filled?: boolean
  /** With `compact`: as wide as its place. */
  stretch?: boolean
  /** With `compact`, a dark label with white text that reads on any photo; the file's name is not drawn. */
  onPicture?: boolean
}>()

const id = useId()
const input = ref<HTMLInputElement | null>(null)

function formatFileSize(bytes: number) {
  if (bytes < 1024) return `${bytes} bytes`
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

const chosen = computed(() => (model.value ? `${model.value.name}, ${formatFileSize(model.value.size)}` : ''))

function onFileChange(event: Event) {
  model.value = (event.target as HTMLInputElement).files?.[0] ?? null
}

defineExpose({
  /** Opens the file chooser, for a button elsewhere that asks for a file. */
  openPicker: () => input.value?.click(),
})

watch(model, (file) => {
  if (!file && input.value) input.value.value = ''
})
</script>

<template>
  <div v-if="compact" :class="['flex flex-col', stretch ? 'items-stretch' : 'items-start']">
    <input
      :id="id"
      ref="input"
      type="file"
      :name="name"
      :accept="accept"
      :capture="capture"
      :disabled="disabled"
      class="peer sr-only"
      @change="onFileChange"
    />
    <label
      :for="id"
      :class="[
        'kf-hit inline-flex min-h-(--kf-control) cursor-pointer items-center justify-center gap-2 rounded-md px-(--kf-px) text-(length:--kf-control-text) font-medium whitespace-nowrap peer-disabled:cursor-not-allowed peer-disabled:opacity-75 peer-focus-visible:outline-2 peer-focus-visible:outline-offset-2 peer-focus-visible:outline-(--kf-focus)',
        onPicture
          ? 'bg-(--kf-on-picture) text-(--kf-on-picture-ink)'
          : filled
            ? 'bg-primary text-(--kf-on-primary) hover:bg-primary/90'
            : inRow
              ? 'bg-default text-ink ring ring-inset ring-edge hover:bg-elevated peer-disabled:hover:bg-default'
              : 'text-ink hover:bg-sunken peer-disabled:hover:bg-transparent',
      ]"
      ><AppIcon v-if="icon" :name="icon" class="size-(--kf-icon)" aria-hidden="true" />{{ label }}</label
    >
    <p v-if="chosen && !inRow && !onPicture" class="break-all text-sm text-ink-muted" data-file-chosen>{{ chosen }}</p>
    <p v-if="error" class="text-error">{{ error }}</p>
  </div>
  <div v-else class="flex flex-col">
    <label :for="id" class="block pb-1.5 text-sm font-medium text-ink">{{ label }}</label>
    <p v-if="hint" :id="`${id}-hint`" class="text-sm text-ink-muted">
      {{ hint }}
    </p>
    <input
      :id="id"
      ref="input"
      type="file"
      :name="name"
      :accept="accept"
      :capture="capture"
      :disabled="disabled"
      :aria-invalid="error ? 'true' : undefined"
      :aria-describedby="[hint ? `${id}-hint` : '', error ? `${id}-error` : ''].filter(Boolean).join(' ') || undefined"
      class="min-h-(--kf-control) w-full min-w-0 rounded-md border border-line-strong bg-surface p-0.5 text-(length:--kf-field-text) text-ink file:mr-3 file:min-h-(--kf-control-sm) file:cursor-pointer file:rounded-md file:border-0 file:bg-sunken file:px-3 file:text-(length:--kf-field-text) file:font-medium file:text-ink"
      @change="onFileChange"
    />
    <p v-if="chosen" class="break-all text-sm text-ink-muted" data-file-chosen>
      {{ chosen }}
    </p>
    <p v-if="error" :id="`${id}-error`" class="text-error">{{ error }}</p>
  </div>
</template>
