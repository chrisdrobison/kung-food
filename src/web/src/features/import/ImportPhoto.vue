<script setup lang="ts">
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import type { ImportPhotoFacts } from './importPhoto'

const keep = defineModel<boolean>('keep', { default: true })

defineProps<{ photo: ImportPhotoFacts; host: string; ofFile?: boolean }>()
</script>

<template>
  <section v-if="photo.state === 'kept' && photo.src" :aria-label="ofFile ? 'The recipe\'s photo' : 'The page\'s photo'" class="space-y-2 sm:max-w-xl" data-import-photo data-photo-state="kept">
    <AppPhoto class="max-w-xs rounded-lg" :alt="ofFile ? 'The photo from the file' : 'The photo copied from the page'" :width="photo.width" :height="photo.height" :src="photo.src" />
    <AppCheckbox v-model="keep" label="Keep this photo" data-import-photo-keep />
    <p class="text-sm text-ink-muted" data-import-photo-note>{{ ofFile ? 'From the file.' : `Copied from the page${host ? ` at ${host}` : ''}.` }}</p>
  </section>
  <p v-else-if="photo.state === 'fetching'" role="status" class="text-ink-muted" data-import-photo data-photo-state="fetching">{{ ofFile ? 'Opening the photo…' : "Looking for the page's photo…" }}</p>
  <p v-else-if="photo.state === 'failed'" class="text-sm text-ink-muted" data-import-photo data-photo-state="failed">{{ ofFile ? 'The photo in the file could not be used.' : "The page's photo could not be copied." }}</p>
</template>
