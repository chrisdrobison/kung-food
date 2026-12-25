<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, useTemplateRef, watch } from 'vue'
import { onBeforeRouteLeave, RouterLink, useRoute, useRouter } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeFactsRow from '@/features/recipe/RecipeFactsRow.vue'
import RecipeFoodConflicts from '@/features/recipe/RecipeFoodConflicts.vue'
import RecipePanels from '@/features/recipe/RecipePanels.vue'
import RecipeSourceLine from '@/features/recipe/RecipeSourceLine.vue'
import { type Recipe, type UnitView, type WeightUnit, parseScale } from '@/features/recipe/recipeModel'
import { getLastUnits } from '@/features/recipe/useRecipeViewSettings'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import { isFocusLost } from '@/features/cookbook/useRecipePanelOfCookbook'
import SharedRecipeComments from '../recipeComments/SharedRecipeComments.vue'
import type { SharedCookbookContents } from './cookbookSharingSource'
import SharedRecipePhoto from './SharedRecipePhoto.vue'
import { saveCopyLabel } from './sharingText'
import { useSavingCopies } from './useSavingCopies'

const props = defineProps<{ recipe: Recipe; cookbook: SharedCookbookContents }>()

const household = useHouseholdStore()
const route = useRoute()
const router = useRouter()
const desktop = useMediaQuery('(min-width: 64rem)')

const marks = computed(() => props.cookbook.recipes.find((listed) => listed.id === props.recipe.id)?.shared)
const { findCopy, isSaving, save } = useSavingCopies(props.cookbook.id, () => props.cookbook.recipes)
const copyId = computed(() => findCopy(props.recipe.id))

// Set once the person starts for another page, which may not have loaded yet, or this one is gone.
let leaving = false
onBeforeRouteLeave(() => {
  leaving = true
})
onBeforeUnmount(() => (leaving = true))

async function saveAndOpen() {
  leaving = false
  const made = await save(props.recipe)
  if (made && !leaving) await router.push(`/recipes/${made}`)
}

async function saveAnother() {
  await saveAndOpen()
  await nextTick()
  // The menu's button is off while it saves, which drops the focus.
  if (isFocusLost()) root.value?.querySelector<HTMLElement>('[aria-label="More for this recipe"]')?.focus()
}

const canComment = computed(() => props.cookbook.role !== 'Viewer')
const readCount = ref<number | null>(null)
const commentCount = computed(() => readCount.value ?? Number(marks.value?.commentCount ?? 0))
const commentsShown = computed(() => canComment.value || commentCount.value > 0)
const commentsWords = computed(() => (commentCount.value === 0 ? 'Comment' : `${commentCount.value} ${commentCount.value === 1 ? 'comment' : 'comments'}`))
const commentsOpen = ref(false)
const root = useTemplateRef<HTMLElement>('root')
const findFocusAfterComments = () =>
  root.value?.querySelector<HTMLElement>('[data-shared-comments-open]') ?? root.value?.querySelector<HTMLElement>('h1')

// An entry about a comment leads here with ?comments, which is dropped so that going back does not open them again.
watch(
  () => route.query.comments,
  (asked) => {
    if (asked === undefined) return
    commentsOpen.value = true
    void router.replace({ query: { ...route.query, comments: undefined } })
  },
  { immediate: true },
)

const menu = computed(() => {
  const items: MenuItem[] = []
  if (props.cookbook.role === 'Editor')
    items.push({ label: 'Edit the recipe', icon: 'lucide:pencil', to: `/cookbooks/shared/${props.cookbook.id}/recipes/${props.recipe.id}/edit`, data: { 'data-shared-recipe-edit': '' } })
  if (copyId.value) items.push({ label: 'Save another copy', icon: 'lucide:plus', data: { 'data-shared-recipe-copy-again': '' }, onSelect: saveAnother })
  return items
})

// The choices last only while the page is open: nothing of a shared recipe is kept on this device.
const scale = ref('1')
const start = getLastUnits()
const units = ref<UnitView>(start.units)
const weightUnit = ref<WeightUnit>(start.weightUnit)

const titleSize = computed(() => (props.recipe.title.length > 40 ? 'text-[1.75rem] lg:text-[2.25rem] xl:text-[2.75rem]' : 'text-[2.125rem] lg:text-[2.75rem] xl:text-[3.75rem]'))
</script>

<template>
  <div ref="root" class="[overflow-wrap:anywhere]" data-shared-recipe-page>
    <header class="lg:grid lg:grid-cols-2" data-recipe-header>
      <div class="relative h-47.5 sm:h-72 lg:order-2 lg:h-auto lg:min-h-100">
        <SharedRecipePhoto
          class="absolute inset-0"
          :household-id="household.householdId"
          :cookbook-id="cookbook.id"
          :recipe-id="recipe.id"
          :title="recipe.title"
          :photo="recipe.photo"
        />
        <RouterLink
          v-if="!desktop"
          :to="`/cookbooks/shared/${cookbook.id}`"
          :aria-label="`Back to ${cookbook.name}`"
          class="absolute top-3.5 left-3 flex size-11 items-center justify-center rounded-full bg-white text-sage-900 shadow-md"
          data-shared-back
        >
          <AppIcon name="lucide:chevron-left" class="size-6" aria-hidden="true" />
        </RouterLink>
      </div>
      <div class="flex min-w-0 flex-col justify-center px-4 pt-3 md:px-6 lg:order-1 lg:bg-tint lg:px-4 lg:py-8.5 xl:pr-8 xl:pl-10" data-recipe-words>
        <div v-if="desktop" class="mb-5">
          <RouterLink :to="`/cookbooks/shared/${cookbook.id}`" class="-ml-1 inline-flex min-h-(--kf-target) items-center gap-1 text-[0.9375rem] font-semibold text-primary no-underline" data-shared-back>
            <AppIcon name="lucide:chevron-left" class="size-4.5 shrink-0" aria-hidden="true" /><span class="[overflow-wrap:anywhere]">{{ cookbook.name }}</span>
          </RouterLink>
        </div>
        <h1 tabindex="-1" class="outline-none [overflow-wrap:anywhere] lg:leading-[1.02]!" :class="titleSize">{{ recipe.title }}</h1>
        <p class="mt-1.5 font-semibold [overflow-wrap:anywhere] sm:mt-3" data-shared-from>From {{ cookbook.householdName }}</p>
        <RecipeFactsRow class="mt-1.5 sm:mt-4" :recipe="recipe" :factor="parseScale(scale)" />
        <RecipeFoodConflicts class="mt-3 -mb-4" :conflicts="recipe.foodConflicts" />
        <div class="mt-3 flex flex-wrap items-center gap-2.5 [--kf-control:3.25rem] [--kf-px:1.125rem] sm:mt-5 lg:[--kf-control:3.125rem]" data-shared-recipe-actions>
          <AppButton v-if="copyId" variant="secondary" class="max-sm:flex-auto" label="In your recipes" icon="lucide:check" :to="`/recipes/${copyId}`" data-shared-recipe-copied />
          <AppButton v-else class="max-sm:flex-auto" :label="saveCopyLabel" icon="lucide:plus" :loading="isSaving(recipe.id)" data-shared-recipe-copy @click="saveAndOpen" />
          <AppButton v-if="commentsShown" variant="secondary" icon="lucide:message-square" :aria-label="commentsWords" data-shared-comments-open @click="commentsOpen = true">
            <span class="max-sm:hidden" data-comments-words>{{ commentsWords }}</span>
            <span v-if="commentCount > 0" class="sm:hidden">{{ commentCount }}</span>
          </AppButton>
          <span v-if="menu.length > 0" class="inline-flex">
            <AppMenu label="More for this recipe" :items="menu">
              <template #trigger><AppIconButton full icon="lucide:ellipsis" label="More for this recipe" :loading="isSaving(recipe.id)" /></template>
            </AppMenu>
          </span>
        </div>
      </div>
    </header>
    <div class="mx-4 mt-3 border-t border-line pt-2.5 md:mx-6 lg:mx-4 lg:mt-0 lg:border-0 lg:pt-9 xl:mx-10">
      <RecipePanels v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" :recipe="recipe" :link-recipes="false" :nutrition="false" />
    </div>
    <div class="px-4 pb-4 md:px-6 md:pb-6 lg:px-4 xl:px-10">
      <div class="mt-8 empty:hidden" data-recipe-foot>
        <RecipeSourceLine :source="recipe.source?.kind === 'file' ? { kind: 'file', fileName: recipe.source.fileName } : recipe.source" />
      </div>
    </div>
    <SharedRecipeComments v-model:open="commentsOpen" :cookbook-id="cookbook.id" :recipe-id="recipe.id" :can-comment="canComment" :focus-after-close="findFocusAfterComments" @count="readCount = $event" />
  </div>
</template>
