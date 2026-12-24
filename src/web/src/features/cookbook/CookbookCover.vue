<script setup lang="ts">
import { computed } from 'vue'
import type { CookbookColour, CookbookCoverDetail } from '@/api'
import RecipeCover from '@/features/recipe/cover/RecipeCover.vue'
import { buildPhotoFacts } from '@/features/recipe/photo/recipePhoto'
import AppPhoto from '@/ui/AppPhoto.vue'
import { chooseBookPaint } from './cookbookColours'

/** A cookbook drawn as a book: its name on a band of its colour, and its picture under it. Its size follows its box's width. */
const props = defineProps<{
  name: string
  /** Absent while it is not known, which draws a neutral book with no picture. */
  colour?: CookbookColour
  cover?: CookbookCoverDetail | null
  householdId: string | null
  /** Set for a cookbook another household shares, so its photo is read through it. */
  cookbookId?: string
  /** The `sizes` of the photo. */
  sizes: string
}>()

const paint = computed(() => chooseBookPaint(props.colour))

const facts = computed(() =>
  props.cover?.photo && props.householdId
    ? buildPhotoFacts({ householdId: props.householdId, recipeId: props.cover.recipeId, cookbookId: props.cookbookId }, props.cover.photo)
    : null,
)
</script>

<template>
  <span class="block [container-type:inline-size]" aria-hidden="true" data-cookbook-cover :data-colour="colour">
    <span
      class="relative flex aspect-[3/4] w-full flex-col overflow-hidden rounded-[4px_10px_10px_4px]"
      :style="{ backgroundColor: paint.fill, color: paint.ink }"
    >
      <span class="block min-h-[27%] flex-none py-[7.5cqw] pr-[6cqw] pl-[13cqw] font-heading text-[min(12.5cqw,1.75rem)] leading-[1.05] font-extrabold tracking-[-0.02em]">
        <span class="line-clamp-4 [overflow-wrap:anywhere]" data-cookbook-cover-name>{{ name }}</span>
      </span>
      <span class="relative block min-h-0 flex-1 overflow-hidden">
        <AppPhoto
          v-if="facts?.sources"
          fill
          lazy
          alt=""
          :sizes="sizes"
          :width="facts.width"
          :height="facts.height"
          :placeholder="facts.placeholder"
          :avif="facts.sources.avif"
          :webp="facts.sources.webp"
          :src="facts.sources.src"
          data-cookbook-cover-photo
          class="absolute inset-0"
        />
        <RecipeCover v-else-if="colour" class="absolute inset-0" :title="cover?.title ?? name" />
      </span>
      <span class="absolute inset-y-0 left-0 w-[5.5cqw] border-r border-(--kf-book-crease) bg-(--kf-book-spine)" />
    </span>
  </span>
</template>
