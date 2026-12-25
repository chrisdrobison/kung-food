<script setup lang="ts">
import { computed } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import RecipeCover from '@/features/recipe/cover/RecipeCover.vue'
import { buildPhotoFacts } from '@/features/recipe/photo/recipePhoto'
import AppPhoto from '@/ui/AppPhoto.vue'

/** A shared recipe's picture: its photo when it is ready, else its drawn cover. */
const props = defineProps<{ householdId: string | null; cookbookId: string; recipeId: string; title: string; photo?: RecipePhotoDetail | null }>()

// A photo still being prepared is not waited for: the page shows it once it is ready, on the next visit.
const facts = computed(() =>
  props.photo && props.householdId && props.photo.state === 'Ready'
    ? buildPhotoFacts({ householdId: props.householdId, cookbookId: props.cookbookId, recipeId: props.recipeId }, props.photo)
    : null,
)
</script>

<template>
  <section aria-label="Photo" class="overflow-hidden" data-recipe-photo>
    <AppPhoto
      v-if="facts"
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
  </section>
</template>
