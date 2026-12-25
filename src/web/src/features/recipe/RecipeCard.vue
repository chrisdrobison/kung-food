<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { RecipeListItem } from '@/api'
import AppPhoto from '@/ui/AppPhoto.vue'
import AppIcon from '@/ui/AppIcon.vue'
import CardVerdicts from './CardVerdicts.vue'
import RecipeCover from './cover/RecipeCover.vue'
import { buildPhotoFacts } from './photo/recipePhoto'
import { formatRecipeLine } from './recipeLine'
import type { Person } from './verdicts'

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
  /** Set on the household's own list, which says "never cooked" and shows the verdicts. */
  own?: boolean
  /** Everyone with a verdict, which gives each their colour. */
  people?: readonly Person[]
  haveEverything?: boolean
  /** "How was it?" stands in place of the verdicts. */
  asks?: boolean
  /** Shows the whole name however long it is, not two lines of it. */
  wholeTitle?: boolean
}>()
const emit = defineEmits<{ howWasIt: [] }>()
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
    props.own,
  ),
)
const verdicts = computed(() => (props.own ? (props.recipe.verdicts ?? []) : []))
const match = computed(() =>
  props.recipe.match && props.recipe.match.kind !== 'Title' ? `${props.recipe.match.kind}: ${props.recipe.match.text}` : null,
)
</script>

<template>
  <!-- On a phone the photo is taken out of the link's flow, so the verdicts stay beside it and outside the link. -->
  <div class="relative max-sm:flex max-sm:min-h-19 max-sm:flex-col max-sm:justify-center max-sm:pl-27.5" data-recipe-card-box>
    <div class="flex items-start gap-1 max-sm:items-center">
      <RouterLink :to="target" class="block min-h-(--kf-target) min-w-0 flex-1 no-underline max-sm:flex max-sm:flex-col max-sm:justify-center" data-recipe-card>
        <span
          aria-hidden="true"
          class="block overflow-hidden rounded-[0.625rem] max-sm:absolute max-sm:top-0 max-sm:left-0 max-sm:h-19 max-sm:w-24 sm:mb-3 sm:aspect-4/3 sm:rounded-[0.875rem]"
          :class="$slots.menu ? 'sm:w-[calc(100%+var(--kf-control-sm)+0.25rem)]' : 'sm:w-full'"
        >
          <AppPhoto
            v-if="facts"
            fill
            lazy
            data-recipe-thumbnail
            alt=""
            sizes="(min-width: 640px) 16rem, 6rem"
            :width="facts.width"
            :height="facts.height"
            :placeholder="facts.placeholder"
            :avif="facts.sources?.avif"
            :webp="facts.sources?.webp"
            :src="facts.sources?.src"
          />
          <span v-else class="block size-full" data-recipe-thumbnail-empty>
            <RecipeCover :title="recipe.title" />
          </span>
        </span>
        <span class="font-heading text-[1.1875rem] leading-tight font-bold break-words text-ink" :class="wholeTitle ? 'block [overflow-wrap:anywhere]' : 'line-clamp-2'" data-recipe-title>{{ recipe.title }}</span>
        <slot name="line">
          <span v-if="line" data-recipe-line class="mt-0.5 block text-sm text-ink-muted">{{ line }}</span>
        </slot>
        <span v-if="fitWords" data-fit-words class="block text-sm text-ink-muted">{{ fitWords }}</span>
        <span v-if="useSoonWords" data-use-soon class="block text-sm text-ink-muted">{{ useSoonWords }}</span>
        <span v-if="match" data-match-line class="block break-words text-sm text-ink-muted">{{ match }}</span>
      </RouterLink>
      <!-- The percentage is of the card's width, so the menu starts under the 4:3 photo. -->
      <div v-if="$slots.menu" class="shrink-0 sm:mt-[calc(75%+0.5rem)]">
        <slot name="menu" />
      </div>
    </div>
    <button
      v-if="asks"
      type="button"
      class="kf-hit mt-1 inline-flex min-h-7 items-center self-start text-sm font-semibold text-primary underline"
      data-how-was-it
      @click="emit('howWasIt')"
    >
      How was it?
    </button>
    <CardVerdicts v-else-if="verdicts.length > 0" :verdicts="verdicts" :people="people ?? []" />
    <p v-if="haveEverything" class="mt-1.5 flex items-center gap-1.5 text-sm font-semibold text-primary" data-have-everything>
      <AppIcon name="lucide:check" class="size-4 shrink-0" />You have everything
    </p>
  </div>
</template>
