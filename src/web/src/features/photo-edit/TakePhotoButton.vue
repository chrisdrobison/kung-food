<script setup lang="ts">
import { useMediaQuery } from '@/layout/useMediaQuery'
import AppFileInput from '@/ui/AppFileInput.vue'

const taken = defineModel<File | null>({ default: null })

// On a computer this would only be a second file chooser.
const phone = useMediaQuery('(pointer: coarse)')
</script>

<template>
  <AppFileInput v-if="phone" v-model="taken" compact label="Take a photo" accept="image/*" capture="environment" name="camera" />
</template>
