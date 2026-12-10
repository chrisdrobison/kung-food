<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { RecipeListItem } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeThumbnail from '@/features/recipe/photo/RecipeThumbnail.vue'
import { takeListNotice } from '@/features/recipe/listNotice'
import { useRecipeList } from '@/features/recipe/useRecipes'
import { useRecipeSearch } from '@/features/recipe/useRecipeSearch'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSearchField from '@/ui/AppSearchField.vue'

const searchPause = 250
const searchMaxLength = 200

const { status, data: recipes, failure, fromCache, retry } = useRecipeList()
const notice = takeListNotice()
const household = useHouseholdStore()

const route = useRoute()
const router = useRouter()
const inTheAddress = () => (typeof route.query.q === 'string' ? route.query.q.trim() : '')

const draft = ref(typeof route.query.q === 'string' ? route.query.q : '')
let committed = inTheAddress()
let timer: ReturnType<typeof setTimeout> | undefined

function commit() {
  clearTimeout(timer)
  const next = draft.value.trim()
  if (next === committed) return
  committed = next
  void router.replace({ query: { ...route.query, q: next || undefined } })
}

function clear() {
  draft.value = ''
  commit()
}

watch(draft, () => {
  clearTimeout(timer)
  timer = setTimeout(commit, searchPause)
})

watch(
  () => route.query.q,
  () => {
    const next = inTheAddress()
    if (next === committed) return
    committed = next
    clearTimeout(timer)
    draft.value = next
  },
)

onBeforeUnmount(() => clearTimeout(timer))

const term = computed(() => (status.value === 'ready' && (recipes.value?.length ?? 0) > 0 ? inTheAddress() : ''))
const search = useRecipeSearch(term)

const listShown = ref(false)
watch(
  [status, term],
  () => {
    if (status.value === 'ready' && !term.value) listShown.value = true
  },
  { immediate: true },
)

const rows = computed<RecipeListItem[] | null>(() => {
  if (!term.value) return recipes.value
  if (search.failure.value) return null
  return search.results.value ?? (listShown.value ? recipes.value : null)
})

const noMatch = computed(() => !!term.value && !search.searching.value && search.results.value?.length === 0)

const statusText = computed(() => {
  if (!term.value) return ''
  if (search.searching.value) return 'Searching…'
  const found = search.results.value
  if (!found || search.failure.value) return ''
  if (found.length === 0) return `No recipes match "${term.value}".`
  return `${found.length} ${found.length === 1 ? 'recipe matches' : 'recipes match'} "${term.value}".`
})

const kindWords = { Ingredient: 'Ingredient', Step: 'Step', Note: 'Note' } as const
const matchLine = (recipe: RecipeListItem) =>
  recipe.match && recipe.match.kind !== 'Title' ? `${kindWords[recipe.match.kind]}: ${recipe.match.text}` : null
</script>

<template>
  <div class="p-4 md:p-6">
    <h1 class="text-2xl font-semibold">Recipes</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <AppAlert v-if="notice" tone="good" class="mt-4 sm:max-w-xl" data-list-notice>{{ notice }}</AppAlert>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading recipes…</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your recipes">{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <div v-else-if="recipes?.length === 0" class="mt-4 space-y-3 sm:max-w-xl">
      <p class="text-ink-muted">No recipes yet. Add the first one for your household.</p>
      <div class="flex flex-wrap gap-3">
        <AppButton label="Add a recipe" to="/recipes/new" />
        <AppButton variant="secondary" label="Import from a web address" to="/recipes/import" />
      </div>
    </div>

    <div v-else class="mt-4 space-y-3 sm:max-w-xl">
      <AppSearchField
        v-model="draft"
        label="Search recipes"
        :maxlength="searchMaxLength"
        data-testid="recipe-search"
        @clear="clear"
        @submit="commit"
      />
      <AppAlert v-if="term && search.fromDevice.value" tone="caution" data-search-on-device>
        Searching the recipes kept on this device.
      </AppAlert>
      <AppAlert v-else-if="fromCache" tone="caution">Showing the recipes saved on this device. You may be offline.</AppAlert>
      <div class="flex flex-wrap gap-3">
        <AppButton variant="secondary" label="Add a recipe" to="/recipes/new" />
        <AppButton variant="secondary" label="Import from a web address" to="/recipes/import" />
      </div>
      <p role="status" data-search-status :class="term ? (noMatch ? '' : 'text-sm text-ink-muted') : 'sr-only'">
        {{ statusText }}
      </p>
      <AppAlert v-if="term && search.failure.value" title="Could not search your recipes">
        {{ search.failure.value.message }}
      </AppAlert>
      <AppButton v-if="noMatch" variant="secondary" label="Clear search" @click="clear" />
      <ul v-if="rows && !noMatch" class="grid gap-3" data-recipe-list>
        <li v-for="recipe in rows" :key="recipe.id">
          <RouterLink
            :to="`/recipes/${recipe.id}`"
            class="flex min-h-11 items-center gap-3 rounded-lg border border-line bg-surface p-3 text-lg font-semibold"
          >
            <RecipeThumbnail :household-id="household.householdId" :recipe-id="recipe.id" :photo="recipe.photo" />
            <span class="min-w-0">
              <span class="block break-words">{{ recipe.title }}</span>
              <span v-if="matchLine(recipe)" data-match-line class="block break-words text-sm font-normal text-ink-muted">{{
                matchLine(recipe)
              }}</span>
            </span>
          </RouterLink>
        </li>
      </ul>
    </div>
  </div>
</template>
