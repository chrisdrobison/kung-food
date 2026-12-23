<script setup lang="ts">
import type { RecipePhotoDetail } from '@/api'
import AppPhoto from '@/ui/AppPhoto.vue'
import RecipeCover from '../cover/RecipeCover.vue'
import { useRecipePhoto } from './useRecipePhoto'

const props = defineProps<{ recipeId: string; title: string; photo?: RecipePhotoDetail | null }>()

const { facts } = useRecipePhoto(props.recipeId, props.photo)
</script>

<template>
  <section aria-label="Photo" class="overflow-hidden" data-recipe-photo :data-photo-state="facts?.state ?? 'none'">
    <AppPhoto
      v-if="facts && facts.state !== 'failed'"
      fill
      :alt="`Photo of ${title}`"
      :width="facts.width"
      :height="facts.height"
      :placeholder="facts.placeholder"
      :avif="facts.sources?.avif"
      :webp="facts.sources?.webp"
      :src="facts.sources?.src"
      sizes="(min-width: 64rem) 50vw, 100vw"
    />
    <RecipeCover v-else :title="title" />
    <p v-if="facts?.state === 'processing'" role="status" class="absolute inset-x-0 bottom-0 bg-surface/90 px-3 py-2 text-sm text-ink-muted" data-photo-preparing>Preparing the photo…</p>
  </section>
</template>
