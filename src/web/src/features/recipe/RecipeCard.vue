<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { RecipeListItem } from '@/api'
import AppIcon from '@/ui/AppIcon.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import { buildPhotoFacts } from './photo/recipePhoto'
import { formatRecipeLine } from './recipeLine'

const props = defineProps<{
  recipe: RecipeListItem
  householdId: string | null
  today: string
  fitWords?: string
  useSoonWords?: string
  /** Where the card leads; the household's own recipe page when absent. */
  to?: string
  /** Set when the recipe is read through a cookbook another household shares, so its photo comes from there. */
  cookbookId?: string
}>()
const target = computed(() => props.to ?? `/recipes/${props.recipe.id}`)

const facts = computed(() =>
  props.recipe.photo && props.recipe.photo.state !== 'Failed'
    ? buildPhotoFacts(props.householdId ? { householdId: props.householdId, recipeId: props.recipe.id, cookbookId: props.cookbookId } : null, props.recipe.photo)
    : null,
)
const line = computed(() =>
  formatRecipeLine(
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
  <div class="flex items-center gap-3 sm:block" data-recipe-card-box>
    <RouterLink
      :to="target"
      tabindex="-1"
      aria-hidden="true"
      class="block size-15 shrink-0 overflow-hidden rounded-lg sm:aspect-4/3 sm:size-auto sm:w-full"
    >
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
    </RouterLink>
    <div class="flex min-w-0 flex-1 items-start gap-1 max-sm:items-center sm:mt-2">
      <RouterLink :to="target" class="block min-h-(--kf-target) min-w-0 flex-1 no-underline max-sm:flex max-sm:flex-col max-sm:justify-center" data-recipe-card>
        <span class="block break-words font-semibold text-ink sm:line-clamp-2" data-recipe-title>{{ recipe.title }}</span>
        <span v-if="line" data-recipe-line class="block text-sm text-ink-muted">{{ line }}</span>
        <span v-if="fitWords" data-fit-words class="block text-sm text-ink-muted">{{ fitWords }}</span>
        <span v-if="useSoonWords" data-use-soon class="block text-sm text-ink-muted">{{ useSoonWords }}</span>
        <span v-if="match" data-match-line class="block break-words text-sm text-ink-muted">{{ match }}</span>
      </RouterLink>
      <slot name="menu" />
    </div>
  </div>
</template>
