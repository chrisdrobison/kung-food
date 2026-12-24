<script setup lang="ts">
import type { CookLogSummaryDetail } from '@/api'
import LastCookNote from '../LastCookNote.vue'
import RecipePicture from '../photo/RecipePicture.vue'
import type { Recipe } from '../recipeModel'

defineProps<{ recipe: Recipe; notInHouse: string; cookLog: CookLogSummaryDetail | null }>()
</script>

<template>
  <div>
    <div class="relative aspect-[2/1] max-h-[40dvh] w-full overflow-hidden rounded-[1.25rem] lg:aspect-[8/3]">
      <RecipePicture class="absolute inset-0" :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" />
    </div>
    <h1 tabindex="-1" class="mt-4 text-[2rem] break-words outline-none lg:mt-6 lg:text-[3.25rem]" data-cook-heading>{{ recipe.title }}</h1>
    <p v-if="notInHouse" class="mt-2 text-[1.0625rem] font-semibold lg:text-lg" data-not-in-house>{{ notInHouse }}</p>
    <LastCookNote class="mt-3 mb-0!" :cook-log="cookLog" />
    <slot />
  </div>
</template>
