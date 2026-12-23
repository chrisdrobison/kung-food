<script setup lang="ts">
import { computed } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import AppPhoto from '@/ui/AppPhoto.vue'
import RecipeCover from '../cover/RecipeCover.vue'
import { buildPhotoFacts } from './recipePhoto'

const props = defineProps<{ householdId: string | null; recipeId: string; title: string; photo?: RecipePhotoDetail | null; cookbookId?: string }>()

const facts = computed(() =>
  props.photo && props.photo.state !== 'Failed'
    ? buildPhotoFacts(props.householdId ? { householdId: props.householdId, recipeId: props.recipeId, cookbookId: props.cookbookId } : null, props.photo)
    : null,
)
</script>

<template>
  <AppPhoto
    v-if="facts"
    class="size-16 shrink-0 rounded-md"
    data-recipe-thumbnail
    alt=""
    square
    lazy
    sizes="4rem"
    :width="facts.width"
    :height="facts.height"
    :placeholder="facts.placeholder"
    :avif="facts.sources?.avif"
    :webp="facts.sources?.webp"
    :src="facts.sources?.src"
  />
  <span v-else class="block size-16 shrink-0 overflow-hidden rounded-md" data-recipe-thumbnail-empty aria-hidden="true">
    <RecipeCover :title="title" />
  </span>
</template>
