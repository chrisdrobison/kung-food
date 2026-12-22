<script setup lang="ts">
import { computed } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import { buildPhotoFacts } from '@/features/recipe/photo/recipePhoto'
import AppPhoto from '@/ui/AppPhoto.vue'

const props = defineProps<{ householdId: string | null; cookbookId: string; recipeId: string; title: string; photo?: RecipePhotoDetail | null }>()

// A photo still being prepared is not waited for: the page shows it once it is ready, on the next visit.
const facts = computed(() =>
  props.photo && props.householdId && props.photo.state === 'Ready'
    ? buildPhotoFacts({ householdId: props.householdId, cookbookId: props.cookbookId, recipeId: props.recipeId }, props.photo)
    : null,
)
</script>

<template>
  <section v-if="facts" aria-label="Photo" class="w-22 self-start sm:w-60" data-recipe-photo>
    <AppPhoto
      fill
      class="aspect-square rounded-lg sm:aspect-4/3"
      :alt="`Photo of ${title}`"
      :width="facts.width"
      :height="facts.height"
      :placeholder="facts.placeholder"
      :avif="facts.sources?.avif"
      :webp="facts.sources?.webp"
      :src="facts.sources?.src"
      sizes="(min-width: 40rem) 15rem, 5.5rem"
    />
  </section>
</template>
