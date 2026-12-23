<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { RecipeListItem } from '@/api'
import type { FitFacts } from '@/features/pantry/pantryFit'
import { formatMinutes } from '@/features/recipe/servings'
import AppButton from '@/ui/AppButton.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'
import MealPicture from './MealPicture.vue'
import { describeShelfFit, type ShelfChip } from './planShelf'

const props = defineProps<{
  /** The cards, in their order. */
  recipes: readonly RecipeListItem[]
  /** Whether the household has no recipe at all. */
  none: boolean
  fits: ReadonlyMap<string, FitFacts> | null
  heldId: string | null
  draggable: boolean
  /** Whether the held recipe's bar stands where the chips are. */
  chipsReplaced?: boolean
}>()
const chip = defineModel<ShelfChip>('chip', { required: true })
const emit = defineEmits<{ press: [recipe: RecipeListItem, byKeyboard: boolean]; dragStart: [recipe: RecipeListItem]; dragEnd: [] }>()

const chips = computed(() => {
  const all: { value: ShelfChip; label: string }[] = [
    { value: 'all', label: 'All' },
    { value: 'have', label: 'Have it all' },
    { value: 'quick', label: '30 min or less' },
  ]
  return all.filter((each) => each.value !== 'have' || props.fits !== null)
})

const describeFit = (id: string) => describeShelfFit(props.fits?.get(id))

function startDrag(event: DragEvent, recipe: RecipeListItem) {
  event.dataTransfer?.setData('text/plain', recipe.title)
  emit('dragStart', recipe)
}
</script>

<template>
  <section class="flex flex-col gap-2 px-4 py-2 sm:gap-2.5 sm:py-3 md:px-6" aria-labelledby="plan-shelf-title">
    <div class="flex flex-wrap items-center gap-x-4 gap-y-2 max-sm:contents">
      <h2 id="plan-shelf-title" class="font-heading text-lg font-bold max-sm:sr-only lg:text-2xl">Pick a dinner</h2>
      <div v-if="!none && !chipsReplaced" class="flex gap-1.5 overflow-x-auto p-0.5" role="group" aria-label="Narrow the recipes">
        <AppToggleChip
          v-for="each in chips"
          :key="each.value"
          class="shrink-0"
          :label="each.label"
          :pressed="chip === each.value"
          :data-plan-shelf-chip="each.value"
          @toggle="chip = each.value"
        />
      </div>
      <RouterLink to="/recipes" class="ml-auto inline-flex min-h-(--kf-target) items-center text-sm font-semibold text-primary underline max-sm:hidden">All recipes</RouterLink>
    </div>

    <div v-if="none" class="flex flex-wrap items-center gap-3">
      <p>There are no recipes to plan yet.</p>
      <AppButton variant="secondary" small label="Go to recipes" to="/recipes" />
    </div>
    <p v-else-if="recipes.length === 0" class="text-ink-muted">No recipe fits.</p>
    <ul v-else class="-m-1.5 flex gap-3 overflow-x-auto p-1.5">
      <li v-for="recipe in recipes" :key="recipe.id" class="w-26 shrink-0 sm:w-32">
        <div class="[&_img]:pointer-events-none" :draggable="draggable ? 'true' : undefined" @dragstart="startDrag($event, recipe)" @dragend="emit('dragEnd')">
          <button
            type="button"
            class="block w-full cursor-pointer rounded-lg text-left"
            :class="heldId === recipe.id ? 'outline-3 outline-offset-3 outline-primary' : ''"
            :aria-pressed="heldId === recipe.id"
            data-plan-card
            :data-recipe-id="recipe.id"
            @click="emit('press', recipe, $event.detail === 0)"
          >
            <span class="block h-17.5 w-full overflow-hidden rounded-lg sm:aspect-4/3 sm:h-auto">
              <MealPicture :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" />
            </span>
            <span class="mt-1 line-clamp-2 text-sm leading-snug font-semibold [overflow-wrap:anywhere]">{{ recipe.title }}</span>
            <span v-if="recipe.totalMinutes != null" class="block text-xs text-ink-muted">{{ formatMinutes(Number(recipe.totalMinutes)) }}</span>
            <span v-if="describeFit(recipe.id)" class="block text-xs" :class="describeFit(recipe.id)!.haveAll ? 'font-semibold text-primary' : 'text-ink-muted'">
              <span v-if="describeFit(recipe.id)!.haveAll" aria-hidden="true">✓ </span>{{ describeFit(recipe.id)!.words }}
            </span>
          </button>
        </div>
      </li>
    </ul>
  </section>
</template>
