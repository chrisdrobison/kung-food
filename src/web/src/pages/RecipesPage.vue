<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { RecipeListItem } from '@/api'
import { todayLocal, whenWords } from '@/features/cookLog/cookLog'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeThumbnail from '@/features/recipe/photo/RecipeThumbnail.vue'
import { takeListNotice } from '@/features/recipe/listNotice'
import { listStatus } from '@/features/recipe/listStatus'
import { cookbookInAddress } from '@/features/cookbook/cookbookFilter'
import { useCookbookList } from '@/features/cookbook/useCookbooks'
import { loadRecipeTags } from '@/features/recipe/recipeSource'
import RenameTag from '@/features/recipe/RenameTag.vue'
import { TAG_FILTER_MAX, TAGS_SHOWN, countTags, renameTagIn, tagKey, tagsInAddress, type TagCount } from '@/features/recipe/tags'
import { useRecipeList } from '@/features/recipe/useRecipes'
import { useRecipeSearch } from '@/features/recipe/useRecipeSearch'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'

const searchPause = 250
const searchMaxLength = 200
const needsConnection = 'Cookbooks need a connection.'

const { status, data: recipes, failure, fromCache, retry } = useRecipeList()
const notice = takeListNotice()
const today = todayLocal()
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

const ready = computed(() => status.value === 'ready' && (recipes.value?.length ?? 0) > 0)
const term = computed(() => (ready.value ? inTheAddress() : ''))
const selected = computed(() => (ready.value ? tagsInAddress(route.query.tag) : []))
const cookbookId = computed(() => (ready.value ? cookbookInAddress(route.query.cookbook) : null))
const filtering = computed(() => !!term.value || selected.value.length > 0 || !!cookbookId.value)
const search = useRecipeSearch(term, selected, cookbookId)

const cookbooks = useCookbookList()
const cookbooksOffline = computed(() => cookbooks.status.value === 'failed' && cookbooks.failure.value?.kind === 'unreachable')
const showCookbooks = computed(
  () => cookbooksOffline.value || (cookbooks.status.value === 'ready' && (cookbooks.data.value?.length ?? 0) > 0),
)
const cookbookOptions = computed(() => [
  { label: 'Any cookbook', value: '' },
  ...(cookbooks.data.value ?? []).map((cookbook) => ({ label: cookbook.name, value: cookbook.id })),
])
const chosenCookbook = computed({
  get: () => cookbookId.value ?? '',
  set: (value: string) => {
    void router.replace({ query: { ...route.query, cookbook: value || undefined } })
  },
})
const cookbookName = computed(() => cookbooks.data.value?.find((cookbook) => cookbook.id === cookbookId.value)?.name)
const cookbookGone = computed(() => !!cookbookId.value && search.failure.value?.kind === 'notFound')
const failureShown = computed(() => !!search.failure.value && !(cookbookId.value && cookbooksOffline.value))
const failureWords = computed(() => {
  const failure = search.failure.value
  if (!failure) return ''
  if (cookbookId.value && failure.kind === 'unreachable') return needsConnection
  return cookbookGone.value ? 'That cookbook is not in this household.' : failure.message
})

const served = ref<TagCount[] | null>(null)
watch(
  ready,
  async (now) => {
    if (now) served.value = await loadRecipeTags()
  },
  { immediate: true },
)
const householdTags = computed(() => served.value ?? countTags(recipes.value ?? []))
const showAllTags = ref(false)
const shownTags = computed(() => {
  const all = householdTags.value
  if (showAllTags.value || all.length <= TAGS_SHOWN) return all
  const chosen = new Set(selected.value.map(tagKey))
  const first = all.slice(0, TAGS_SHOWN)
  return [...first, ...all.slice(TAGS_SHOWN).filter((tag) => chosen.has(tagKey(tag.label)))]
})
const isSelected = (label: string) => selected.value.some((tag) => tagKey(tag) === tagKey(label))

function toggleTag(label: string) {
  const next = isSelected(label)
    ? selected.value.filter((tag) => tagKey(tag) !== tagKey(label))
    : [...selected.value, label].slice(0, TAG_FILTER_MAX)
  void router.replace({ query: { ...route.query, tag: next.length > 0 ? next : undefined } })
}

const renameNotice = ref('')

async function renamed(from: string, now: TagCount) {
  const fromKey = tagKey(from)
  if (recipes.value) recipes.value = recipes.value.map((r) => ({ ...r, tags: renameTagIn(r.tags, fromKey, now.label) }))
  served.value = (await loadRecipeTags()) ?? served.value
  renameNotice.value = `Renamed ${from} to ${now.label}.`
  if (selected.value.some((tag) => tagKey(tag) === fromKey)) {
    const next = [...new Set(selected.value.map((tag) => (tagKey(tag) === fromKey ? now.label : tag)))]
    await router.replace({ query: { ...route.query, tag: next } })
  } else if (filtering.value) await search.refresh()
}

function clearAll() {
  draft.value = ''
  clearTimeout(timer)
  committed = ''
  void router.replace({ query: { ...route.query, q: undefined, tag: undefined, cookbook: undefined } })
}

const listShown = ref(false)
watch(
  [status, filtering],
  () => {
    if (status.value === 'ready' && !filtering.value) listShown.value = true
  },
  { immediate: true },
)

const rows = computed<RecipeListItem[] | null>(() => {
  if (!filtering.value) return recipes.value
  if (search.failure.value) return null
  return search.results.value ?? (listShown.value ? recipes.value : null)
})

const noMatch = computed(() => filtering.value && !search.searching.value && search.results.value?.length === 0)

const statusText = computed(() => {
  if (!filtering.value) return ''
  if (search.searching.value) return 'Searching…'
  const found = search.results.value
  if (!found || search.failure.value) return ''
  return listStatus({ term: term.value, tags: selected.value, count: found.length, cookbook: cookbookId.value ? (cookbookName.value ?? 'chosen') : undefined })
})

const kindWords = { Ingredient: 'Ingredient', Step: 'Step', Note: 'Note', Tag: 'Tag' } as const
const matchLine = (recipe: RecipeListItem) =>
  recipe.match && recipe.match.kind !== 'Title' ? `${kindWords[recipe.match.kind]}: ${recipe.match.text}` : null
</script>

<template>
  <div class="p-4 md:p-6">
    <div class="flex flex-wrap items-center justify-between gap-3">
      <h1 class="text-2xl font-semibold">Recipes</h1>
      <AppButton variant="quiet" label="Cookbooks" to="/cookbooks" class="lg:hidden" data-cookbooks-link />
    </div>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <AppAlert v-if="notice" tone="good" class="mt-4 sm:max-w-xl" data-list-notice>{{ notice }}</AppAlert>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading recipes…</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your recipes">{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <div v-else-if="recipes?.length === 0" class="mt-4 space-y-3 sm:max-w-xl">
      <p class="text-ink-muted">No recipes yet.</p>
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
      <fieldset v-if="householdTags.length > 0" class="space-y-2" data-tag-filter>
        <legend class="mb-1 text-sm font-medium">Filter by tag</legend>
        <div class="flex flex-wrap gap-2">
          <AppToggleChip
            v-for="tag in shownTags"
            :key="tag.label"
            :label="tag.label"
            :count="tag.count"
            :pressed="isSelected(tag.label)"
            data-tag-toggle
            @toggle="toggleTag(tag.label)"
          />
        </div>
        <AppButton
          v-if="!showAllTags && householdTags.length > shownTags.length"
          variant="quiet"
          label="Show all tags"
          @click="showAllTags = true"
        />
      </fieldset>
      <RenameTag v-if="householdTags.length > 0" :tags="householdTags" @renamed="renamed" />
      <p role="status" class="text-sm text-ink-muted" data-tag-rename-notice>{{ renameNotice }}</p>
      <div v-if="showCookbooks" data-cookbook-filter>
        <AppSelect v-model="chosenCookbook" label="Filter by cookbook" :options="cookbookOptions" :disabled="cookbooksOffline" />
        <p v-if="cookbooksOffline" class="mt-1 text-sm text-ink-muted" data-cookbook-offline>{{ needsConnection }}</p>
      </div>
      <AppAlert v-if="filtering && search.fromDevice.value" tone="caution" data-search-on-device>
        Searching the recipes kept on this device.
      </AppAlert>
      <AppAlert v-else-if="fromCache" tone="caution">Showing the recipes saved on this device. You may be offline.</AppAlert>
      <div class="flex flex-wrap gap-3">
        <AppButton variant="secondary" label="Add a recipe" to="/recipes/new" />
        <AppButton variant="secondary" label="Import from a web address" to="/recipes/import" />
      </div>
      <p role="status" data-search-status :class="filtering ? (noMatch ? '' : 'text-sm text-ink-muted') : 'sr-only'">
        {{ statusText }}
      </p>
      <AppAlert v-if="filtering && failureShown" title="Could not search your recipes">{{ failureWords }}</AppAlert>
      <AppButton
        v-if="noMatch || cookbookGone"
        variant="secondary"
        :label="selected.length > 0 || cookbookId ? 'Clear search and filters' : 'Clear search'"
        @click="clearAll"
      />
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
              <span v-if="recipe.lastCookedOn" data-last-cooked class="block text-sm font-normal text-ink-muted">Cooked {{
                whenWords(recipe.lastCookedOn, today)
              }}</span>
              <span v-if="recipe.tags?.length" data-row-tags class="block break-words text-sm font-normal text-ink-muted">{{
                recipe.tags.join(', ')
              }}</span>
            </span>
          </RouterLink>
        </li>
      </ul>
    </div>
  </div>
</template>
