<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import CropPhotoButton from '@/features/photo-edit/CropPhotoButton.vue'
import { isShowableImage } from './importSource'

const file = defineModel<File | null>('file', { default: null })

const url = ref<string | null>(null)
const broken = ref(false)
const shown = computed(() => url.value !== null && !broken.value)

function release() {
  if (url.value) URL.revokeObjectURL(url.value)
  url.value = null
}

watch(
  file,
  (chosen) => {
    release()
    broken.value = false
    if (chosen && isShowableImage(chosen)) url.value = URL.createObjectURL(chosen)
  },
  { immediate: true },
)

onBeforeUnmount(release)
</script>

<template>
  <div v-if="shown && file" class="flex flex-col items-start" data-import-file-preview>
    <img :src="url!" alt="The chosen photo" class="max-h-48 max-w-full rounded-lg" @error="broken = true" />
    <div class="-ml-(--kf-px)">
      <CropPhotoButton :file="file" @use="file = $event" />
    </div>
  </div>
</template>
