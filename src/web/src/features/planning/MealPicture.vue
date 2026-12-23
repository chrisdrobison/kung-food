<script setup lang="ts">
import { computed } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeCover from '@/features/recipe/cover/RecipeCover.vue'
import { buildPhotoFacts } from '@/features/recipe/photo/recipePhoto'
import AppPhoto from '@/ui/AppPhoto.vue'

const props = defineProps<{ recipeId: string; title: string; photo?: RecipePhotoDetail | null }>()

const household = useHouseholdStore()
const facts = computed(() =>
  props.photo && props.photo.state !== 'Failed' && household.householdId
    ? buildPhotoFacts({ householdId: household.householdId, recipeId: props.recipeId }, props.photo)
    : null,
)
</script>

<template>
  <span class="block size-full overflow-hidden" aria-hidden="true">
    <AppPhoto
      v-if="facts"
      fill
      lazy
      alt=""
      sizes="(min-width: 40rem) 14rem, 6rem"
      :width="facts.width"
      :height="facts.height"
      :placeholder="facts.placeholder"
      :avif="facts.sources?.avif"
      :webp="facts.sources?.webp"
      :src="facts.sources?.src"
    />
    <RecipeCover v-else :title="title" />
  </span>
</template>
