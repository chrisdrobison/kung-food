<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { RecipeListItem } from '@/api'
import AppIcon from '@/ui/AppIcon.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import { photoFacts } from './photo/recipePhoto'
import { recipeLine } from './recipeLine'

const props = defineProps<{ recipe: RecipeListItem; householdId: string | null; today: string }>()

const facts = computed(() =>
  props.recipe.photo && props.recipe.photo.state !== 'Failed'
    ? photoFacts(props.householdId ? { householdId: props.householdId, recipeId: props.recipe.id } : null, props.recipe.photo)
    : null,
)
const line = computed(() =>
  recipeLine(
    props.recipe.totalMinutes == null ? undefined : Number(props.recipe.totalMinutes),
    props.recipe.lastCookedOn ?? undefined,
    props.today,
  ),
)
const match = computed(() =>
  props.recipe.match && props.recipe.match.kind !== 'Title' ? `${props.recipe.match.kind}: ${props.recipe.match.text}` : null,
)
</script>

<template>
  <RouterLink
    :to="`/recipes/${recipe.id}`"
    class="flex min-h-(--kf-target) items-center gap-3 no-underline sm:block"
    data-recipe-card
  >
    <span class="block size-15 shrink-0 overflow-hidden rounded-lg sm:aspect-4/3 sm:size-auto sm:w-full">
      <AppPhoto
        v-if="facts"
        fill
        lazy
        data-recipe-thumbnail
        alt=""
        sizes="(min-width: 640px) 16rem, 4rem"
        :width="facts.width"
        :height="facts.height"
        :placeholder="facts.placeholder"
        :avif="facts.sources?.avif"
        :webp="facts.sources?.webp"
        :src="facts.sources?.src"
      />
      <span v-else class="flex size-full items-center justify-center bg-sunken text-ink-muted" data-recipe-thumbnail-empty aria-hidden="true">
        <AppIcon name="lucide:image" class="size-6" />
      </span>
    </span>
    <span class="min-w-0 sm:mt-2 sm:block">
      <span class="block break-words font-semibold text-ink sm:line-clamp-2" data-recipe-title>{{ recipe.title }}</span>
      <span v-if="line" data-recipe-line class="block text-sm text-ink-muted">{{ line }}</span>
      <span v-if="match" data-match-line class="block break-words text-sm text-ink-muted">{{ match }}</span>
    </span>
  </RouterLink>
</template>
