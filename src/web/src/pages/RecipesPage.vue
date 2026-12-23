<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { RecipeListItem } from '@/api'
import { getTodayDate } from '@/features/planning/weekDates'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { sortByFewestToBuy, formatFitStatus, formatFitWords, sortBySoonestExpiry, formatUseSoonStatus, formatUseSoonWords } from '@/features/pantry/pantryFit'
import { useRecipeFits } from '@/features/pantry/useRecipeFits'
import { formatListStatus } from '@/features/recipe/listStatus'
import { formatPhoneLine } from '@/features/cookbookActivity/cookbookActivityText'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import { parseCookbookIdFromAddress } from '@/features/cookbook/cookbookFilter'
import RecipeCard from '@/features/recipe/RecipeCard.vue'
import RecipeFilterSheet from '@/features/recipe/RecipeFilterSheet.vue'
import { pickTopEntries } from '@/features/recipe/sideBarEntries'
import { TAG_FILTER_MAX, countTags, renameTagIn, buildTagKey, parseTagsFromAddress, type TagCount } from '@/features/recipe/tags'
import { useCookbooksAndTagsStore } from '@/features/recipe/useCookbooksAndTagsStore'
import { useRecipeList } from '@/features/recipe/useRecipes'
import { useRecipeSearch } from '@/features/recipe/useRecipeSearch'
import { useMediaQuery } from '@/ui/useMediaQuery'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'

const searchPause = 250
const searchMaxLength = 200
const needsConnection = 'Cookbooks need a connection.'

const { status, data: recipes, failure, fromCache, retry } = useRecipeList()
const today = getTodayDate()
const household = useHouseholdStore()
const activity = useCookbookActivity()

const route = useRoute()
const router = useRouter()
const readSearchFromAddress = () => (typeof route.query.q === 'string' ? route.query.q.trim() : '')

const draft = ref(typeof route.query.q === 'string' ? route.query.q : '')
let committed = readSearchFromAddress()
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
    const next = readSearchFromAddress()
    if (next === committed) return
    committed = next
    clearTimeout(timer)
    draft.value = next
  },
)

onBeforeUnmount(() => clearTimeout(timer))

const ready = computed(() => status.value === 'ready' && (recipes.value?.length ?? 0) > 0)
const term = computed(() => (ready.value ? readSearchFromAddress() : ''))
const selected = computed(() => (ready.value ? parseTagsFromAddress(route.query.tag) : []))
const cookbookId = computed(() => (ready.value ? parseCookbookIdFromAddress(route.query.cookbook) : null))
const filtering = computed(() => !!term.value || selected.value.length > 0 || !!cookbookId.value)
const search = useRecipeSearch(term, selected, cookbookId)
const pantryOn = computed(() => ready.value && (route.query.sort === 'pantry' || route.query.sort === 'expiring'))
const expiring = computed(() => pantryOn.value && route.query.sort === 'expiring')
const pantry = useRecipeFits(pantryOn)

const groups = useCookbooksAndTagsStore()
onMounted(() => void groups.refresh(true))
const desktop = useMediaQuery('(min-width: 64rem)')

const cookbooksOffline = computed(() => groups.cookbooksOffline)
const cookbookName = computed(() => groups.cookbooks.find((cookbook) => cookbook.id === cookbookId.value)?.name)
const cookbookGone = computed(() => !!cookbookId.value && search.failure.value?.kind === 'notFound')
const failureShown = computed(() => !!search.failure.value && !(cookbookId.value && cookbooksOffline.value))
const failureWords = computed(() => {
  const failure = search.failure.value
  if (!failure) return ''
  if (cookbookId.value && failure.kind === 'unreachable') return needsConnection
  return cookbookGone.value ? 'That cookbook is not in this household.' : failure.message
})

const householdTags = computed<TagCount[]>(() => (groups.loaded ? groups.tags : countTags(recipes.value ?? [])))
const isSelected = (label: string) => selected.value.some((tag) => buildTagKey(tag) === buildTagKey(label))

const chips = computed(() => [
  ...(cookbooksOffline.value
    ? []
    : pickTopEntries(
        groups.cookbooks.map((cookbook) => ({ id: cookbook.id, name: cookbook.name, count: cookbook.recipeCount })),
        (cookbook) => cookbook.id === cookbookId.value,
      ).map((cookbook) => ({ kind: 'cookbook' as const, key: cookbook.id, label: cookbook.name }))),
  ...pickTopEntries(
    householdTags.value.map((tag) => ({ name: tag.label, count: tag.count })),
    (tag) => isSelected(tag.name),
  ).map((tag) => ({ kind: 'tag' as const, key: buildTagKey(tag.name), label: tag.name })),
])

function toggleTag(label: string) {
  const next = isSelected(label)
    ? selected.value.filter((tag) => buildTagKey(tag) !== buildTagKey(label))
    : [...selected.value, label].slice(0, TAG_FILTER_MAX)
  void router.replace({ query: { ...route.query, tag: next.length > 0 ? next : undefined } })
}

function togglePantry() {
  void router.replace({ query: { ...route.query, sort: pantryOn.value ? undefined : 'pantry' } })
}

function chooseOrder(order: string | undefined) {
  if (order === 'pantry' || order === 'expiring') void router.replace({ query: { ...route.query, sort: order } })
}

const orders = [
  { label: 'Fewest to buy', value: 'pantry' },
  { label: 'Use soon', value: 'expiring' },
]

function chooseCookbook(id: string) {
  void router.replace({ query: { ...route.query, cookbook: cookbookId.value === id ? undefined : id } })
}

const filterOpen = ref(false)
const filtersOn = computed(() => selected.value.length + (cookbookId.value ? 1 : 0))
const filterName = computed(() => (filtersOn.value > 0 ? `Filter, ${filtersOn.value} on` : 'Filter'))

const addItems: MenuItem[] = [
  { label: 'Write it', icon: 'lucide:pencil', to: '/recipes/new' },
  { label: 'Web address', icon: 'lucide:globe', to: '/recipes/import?source=url' },
  { label: 'Photo or file', icon: 'lucide:file-up', to: '/recipes/import?source=file' },
  { label: 'Pasted text', icon: 'lucide:clipboard-paste', to: '/recipes/import?source=text' },
]

const renameNotice = ref('')

async function applyTagRename(from: string, now: TagCount) {
  const fromKey = buildTagKey(from)
  if (recipes.value) recipes.value = recipes.value.map((r) => ({ ...r, tags: renameTagIn(r.tags, fromKey, now.label) }))
  renameNotice.value = `Renamed ${from} to ${now.label}.`
  if (selected.value.some((tag) => buildTagKey(tag) === fromKey)) {
    const next = [...new Set(selected.value.map((tag) => (buildTagKey(tag) === fromKey ? now.label : tag)))]
    await router.replace({ query: { ...route.query, tag: next } })
  } else if (filtering.value) await search.refresh()
}

function clearAll() {
  draft.value = ''
  clearTimeout(timer)
  committed = ''
  void router.replace({ query: { ...route.query, q: undefined, tag: undefined, cookbook: undefined, sort: undefined } })
}

const listShown = ref(false)
watch(
  [status, filtering],
  () => {
    if (status.value === 'ready' && !filtering.value) listShown.value = true
  },
  { immediate: true },
)

const found = computed<RecipeListItem[] | null>(() => {
  if (!filtering.value) return recipes.value
  if (search.failure.value) return null
  return search.results.value ?? (listShown.value ? recipes.value : null)
})

const fitted = computed(() => (pantryOn.value ? pantry.fits.value : null))
const rows = computed(() => {
  if (!found.value || !fitted.value) return found.value
  return (expiring.value ? sortBySoonestExpiry : sortByFewestToBuy)(found.value, (recipe) => fitted.value?.get(recipe.id))
})
const getWords = (recipe: RecipeListItem) => {
  const fit = fitted.value?.get(recipe.id)
  return fit ? formatFitWords(fit) : undefined
}

const getUseSoonWords = (recipe: RecipeListItem) => {
  const fit = fitted.value?.get(recipe.id)
  return fit ? formatUseSoonWords(fit, today) : undefined
}

const noMatch = computed(() => filtering.value && !search.searching.value && search.results.value?.length === 0)

const pantryText = computed(() => {
  if (!pantryOn.value) return ''
  if (pantry.state.value === 'empty') return 'Your pantry is empty.'
  if (pantry.state.value === 'offline') return 'What can I make needs a connection.'
  if (!fitted.value) return ''
  const shown = (rows.value ?? []).map((recipe) => fitted.value?.get(recipe.id))
  return expiring.value ? formatUseSoonStatus(shown) : formatFitStatus(shown)
})

const filterText = computed(() => {
  if (!filtering.value) return ''
  const results = search.results.value
  if (!results || search.failure.value) return ''
  return formatListStatus({ term: term.value, tags: selected.value, count: results.length, cookbook: cookbookId.value ? (cookbookName.value ?? 'chosen') : undefined })
})

const statusText = computed(() => {
  if (filtering.value && search.searching.value) return 'Searching…'
  return [filterText.value, pantryText.value].filter(Boolean).join(' ')
})
</script>

<template>
  <div class="p-4 md:p-6">
    <!-- Two lines when a side panel leaves too little room for one. -->
    <div class="@container">
      <div class="flex flex-wrap items-center gap-x-3 gap-y-2 lg:@min-[52rem]:flex-nowrap">
        <div class="flex items-baseline gap-2">
          <h1 class="text-title font-semibold">Recipes</h1>
          <span v-if="desktop && recipes?.length" class="text-lg text-ink-muted tabular-nums" data-recipe-count>{{ recipes.length }}</span>
        </div>
        <template v-if="recipes && recipes.length > 0">
          <AppMenu label="Add a recipe" :items="addItems" class="order-2 ml-auto lg:@min-[52rem]:order-4">
            <template #trigger>
              <AppButton v-if="desktop" label="Add" icon="lucide:plus" aria-label="Add a recipe" data-add-recipe />
              <AppIconButton v-else icon="lucide:plus" label="Add a recipe" variant="primary" full data-add-recipe />
            </template>
          </AppMenu>
          <div class="order-3 flex w-full items-center gap-2 lg:@min-[52rem]:w-auto lg:@min-[52rem]:flex-1 lg:@min-[52rem]:justify-end">
            <AppSearchField
              v-model="draft"
              label="Search recipes"
              placeholder="Search recipes"
              hide-label
              :maxlength="searchMaxLength"
              class="min-w-0 flex-1 lg:@min-[52rem]:max-w-md lg:@min-[52rem]:basis-96"
              data-testid="recipe-search"
              @clear="clear"
              @submit="commit"
            />
            <AppToggleChip
              v-if="desktop"
              class="shrink-0"
              icon="lucide:chef-hat"
              label="What can I make"
              :pressed="pantryOn"
              data-pantry-sort
              @toggle="togglePantry"
            />
            <AppButton
              v-if="desktop"
              variant="secondary"
              :label="filtersOn > 0 ? `Filter · ${filtersOn}` : 'Filter'"
              icon="lucide:sliders-horizontal"
              class="shrink-0"
              :aria-label="filterName"
              data-filter-open
              @click="filterOpen = true"
            />
            <AppIconButton
              v-else
              icon="lucide:sliders-horizontal"
              :label="filterName"
              :badge="filtersOn"
              variant="secondary"
              full
              data-filter-open
              @click="filterOpen = true"
            />
          </div>
        </template>
      </div>
    </div>
    <RouterLink
      v-if="!desktop && activity.total > 0"
      to="/cookbooks"
      class="mt-3 inline-flex min-h-(--kf-hit) items-center text-sm font-semibold text-accent-soft-ink underline"
      data-new-in-cookbooks
    >
      {{ formatPhoneLine(activity.total) }}
    </RouterLink>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading recipes…</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your recipes">{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <div v-else-if="recipes?.length === 0" class="mt-6 space-y-3 sm:max-w-xl" data-no-recipes>
      <h2 class="text-lg font-semibold">Add your first recipe</h2>
      <div class="flex flex-wrap gap-3">
        <AppButton label="Write it" to="/recipes/new" />
        <AppButton variant="secondary" label="Web address" to="/recipes/import?source=url" />
        <AppButton variant="secondary" label="Photo or file" to="/recipes/import?source=file" />
        <AppButton variant="secondary" label="Pasted text" to="/recipes/import?source=text" />
      </div>
    </div>

    <template v-else>
      <div
        v-if="!desktop"
        role="group"
        aria-label="Cookbooks and tags"
        class="-mx-4 flex gap-2 overflow-x-auto overflow-y-hidden px-4 py-1.5 pointer-coarse:gap-3"
        data-chip-row
      >
        <AppToggleChip class="shrink-0" icon="lucide:chef-hat" label="What can I make" :pressed="pantryOn" data-pantry-sort @toggle="togglePantry" />
        <AppToggleChip
          v-for="chip in chips"
          :key="`${chip.kind}:${chip.key}`"
          class="shrink-0"
          :icon="chip.kind === 'cookbook' ? 'lucide:book' : 'lucide:hash'"
          :label="chip.label"
          :pressed="chip.kind === 'cookbook' ? cookbookId === chip.key : isSelected(chip.label)"
          :data-chip="chip.kind"
          @toggle="chip.kind === 'cookbook' ? chooseCookbook(chip.key) : toggleTag(chip.label)"
        />
      </div>
      <div class="mt-2 space-y-3 lg:mt-4">
        <AppAlert v-if="filtering && search.fromDevice.value" tone="caution" data-search-on-device>
          Searching the recipes kept on this device.
        </AppAlert>
        <AppAlert v-else-if="fromCache" tone="caution">Showing the recipes saved on this device. You may be offline.</AppAlert>
        <div v-if="filtering || pantryOn" class="flex flex-wrap items-center gap-x-3">
          <p role="status" data-search-status :class="noMatch ? '' : 'text-sm text-ink-muted'">{{ statusText }}</p>
          <AppSegmentedControl
            v-if="fitted"
            class="w-auto"
            nowrap
            label="Order"
            :model-value="expiring ? 'expiring' : 'pantry'"
            :options="orders"
            data-pantry-order
            @update:model-value="chooseOrder"
          />
          <RouterLink v-if="pantryOn && pantry.state.value === 'empty'" to="/pantry" class="inline-flex min-h-(--kf-hit) items-center text-sm underline" data-pantry-link
            >Open the pantry</RouterLink
          >
          <AppButton variant="quiet" small label="Clear" :aria-label="noMatch || cookbookGone ? 'Clear search and filters' : 'Clear'" data-clear-filters @click="clearAll" />
        </div>
        <p v-else role="status" data-search-status class="sr-only" />
        <AppAlert v-if="pantryOn && pantry.state.value === 'failed'" title="Could not check the pantry" data-pantry-failed>{{ pantry.message.value }}</AppAlert>
        <AppAlert v-if="filtering && failureShown" title="Could not search your recipes">{{ failureWords }}</AppAlert>
        <ul
          v-if="rows && !noMatch"
          class="grid grid-cols-1 gap-x-4 gap-y-3 sm:grid-cols-[repeat(auto-fill,minmax(13rem,1fr))] sm:gap-y-6"
          data-recipe-list
        >
          <li v-for="recipe in rows" :key="recipe.id">
            <RecipeCard :recipe="recipe" :household-id="household.householdId" :today="today" :fit-words="getWords(recipe)" :use-soon-words="getUseSoonWords(recipe)" />
          </li>
        </ul>
      </div>
    </template>

    <RecipeFilterSheet
      v-model:open="filterOpen"
      :cookbooks="groups.cookbooks"
      :cookbooks-offline="cookbooksOffline"
      :tags="householdTags"
      :selected-tags="selected"
      :cookbook-id="cookbookId"
      :rename-notice="renameNotice"
      @toggle-tag="toggleTag"
      @choose-cookbook="chooseCookbook"
      @renamed="applyTagRename"
    />
  </div>
</template>
