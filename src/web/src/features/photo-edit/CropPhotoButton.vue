<script setup lang="ts">
import { ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import PhotoCropSheet from './PhotoCropSheet.vue'

defineProps<{ file: File; onPicture?: boolean }>()
const emit = defineEmits<{ use: [file: File] }>()
const open = ref(false)
</script>

<template>
  <AppButton class="whitespace-nowrap" :variant="onPicture ? 'picture' : 'quiet'" label="Crop and rotate" @click="open = true" />
  <PhotoCropSheet v-model:open="open" :file="file" @use="emit('use', $event)" />
</template>
