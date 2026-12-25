<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { CookLogEntryDetail, RecipeListItem } from '@/api'
import { getTodayDate } from '@/features/planning/weekDates'
import { useOnline } from '@/features/export/useOnline'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import CookLogDialog from '@/features/cookLog/CookLogDialog.vue'
import { formatScaleText } from '@/features/cookLog/cookLog'
import { getFailureMessage, loadCookLog, refreshSummary } from '@/features/cookLog/cookLogSource'
import { sortByFewestToBuy, formatFitStatus, formatFitWords, sortBySoonestExpiry, formatUseSoonStatus, formatUseSoonWords } from '@/features/pantry/pantryFit'
import { useRecipeFits } from '@/features/pantry/useRecipeFits'
import { formatListStatus, formatRecipeCount } from '@/features/recipe/listStatus'
import { formatPhoneLine } from '@/features/cookbookActivity/cookbookActivityText'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import RecipeCard from '@/features/recipe/RecipeCard.vue'
import RecipeFilterSheet from '@/features/recipe/RecipeFilterSheet.vue'
import {
  buildFilterQuery,
  countByCookbook,
  countByTag,
  countFiltersOn,
  filterRecipes,
  hasEverything,
  noFilters,
  parseFiltersFromAddress,
  parseOrderFromAddress,
  type ListOrder,
  type RecipeFilters,
} from '@/features/recipe/recipeFilters'
import { TAG_FILTER_MAX, countTags, renameTagIn, buildTagKey, type TagCount } from '@/features/recipe/tags'
import { useCookbooksAndTagsStore } from '@/features/recipe/useCookbooksAndTagsStore'
import { useRecipeList } from '@/features/recipe/useRecipes'
import { useRecipeSearch } from '@/features/recipe/useRecipeSearch'
import { isAwaitingVerdict, listPeople } from '@/features/recipe/verdicts'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppLongRows from '@/ui/AppLongRows.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'

const searchPause = 250
const searchMaxLength = 200

const { status, data: recipes, failure, fromCache, retry, reload } = useRecipeList()
const today = getTodayDate()
const household = useHouseholdStore()
const activity = useCookbookActivity()
const online = useOnline()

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
const total = computed(() => recipes.value?.length ?? 0)
const term = computed(() => (ready.value ? readSearchFromAddress() : ''))
const search = useRecipeSearch(term)

const groups = useCookbooksAndTagsStore()
onMounted(() => void groups.refresh(true))
const desktop = useMediaQuery('(min-width: 64rem)')
const wide = useMediaQuery('(min-width: 80rem)')
const roomy = useMediaQuery('(min-width: 40rem)')
const filterOpen = ref(false)

const address = computed(() => (ready.value ? parseFiltersFromAddress(route.query) : noFilters))
const order = computed(() => (ready.value ? parseOrderFromAddress(route.query.sort) : null))
const people = computed(() => listPeople(recipes.value ?? []))

const pantry = useRecipeFits(ready)
const pantryReasons = { empty: 'Your pantry is empty.', offline: 'The pantry needs a connection.', failed: 'Could not check the pantry.' }
const pantryProblem = computed(() => {
  const state = online.value ? pantry.state.value : 'offline'
  return state === 'empty' || state === 'offline' || state === 'failed' ? state : null
})
const fits = computed(() => (pantryProblem.value ? null : pantry.fits.value))
const wantsPantry = computed(() => address.value.makeNow || !!order.value)
const waiting = computed(() => address.value.makeNow && !pantryProblem.value && !fits.value)

/** The filters in force: people the list does not know are left out, and "can make now" when the pantry cannot answer. */
const applied = computed<RecipeFilters>(() => ({
  ...address.value,
  liked: address.value.liked.filter((id) => people.value.some((person) => person.id === id)),
  makeNow: address.value.makeNow && !pantryProblem.value,
}))
const filtersOn = computed(() => countFiltersOn(applied.value))

const cookbooksOffline = computed(() => groups.cookbooksOffline)
const cookbookProblem = computed(() => {
  const id = applied.value.cookbook
  if (!id) return ''
  if (cookbooksOffline.value) return 'Cookbooks need a connection.'
  const known = groups.cookbooks.some((cookbook) => cookbook.id === id) || (recipes.value ?? []).some((recipe) => recipe.cookbookIds?.includes(id))
  return groups.loaded && !known ? 'That cookbook is not in this household.' : ''
})

const listShown = ref(false)
watch(
  [status, term],
  () => {
    if (status.value === 'ready' && !term.value) listShown.value = true
  },
  { immediate: true },
)

/** What the filters narrow: the search's answer, or every recipe. */
const found = computed<RecipeListItem[] | null>(() => {
  if (!term.value) return recipes.value
  if (search.failure.value) return null
  return search.results.value ?? (listShown.value ? recipes.value : null)
})
const shown = computed(() => (found.value && !cookbookProblem.value && !waiting.value ? filterRecipes(found.value, applied.value, fits.value) : null))
const rows = computed(() => {
  if (!shown.value || !order.value || !fits.value) return shown.value
  return (order.value === 'expiring' ? sortBySoonestExpiry : sortByFewestToBuy)(shown.value, (recipe) => fits.value?.get(recipe.id))
})

const fitWordsShown = computed(() => (applied.value.makeNow || !!order.value) && !!fits.value)
const getWords = (recipe: RecipeListItem) => {
  const fit = fitWordsShown.value ? fits.value?.get(recipe.id) : undefined
  return fit ? formatFitWords(fit) : undefined
}
const getUseSoonWords = (recipe: RecipeListItem) => {
  const fit = fitWordsShown.value ? fits.value?.get(recipe.id) : undefined
  return fit ? formatUseSoonWords(fit, today) : undefined
}

const answered = computed(() => !term.value || (!search.searching.value && !search.failure.value && search.results.value !== null))
const noMatch = computed(() => answered.value && shown.value?.length === 0 && (!!term.value || filtersOn.value > 0))

const pantryText = computed(() => {
  if (!wantsPantry.value) return ''
  if (pantryProblem.value === 'empty' || pantryProblem.value === 'offline') return pantryReasons[pantryProblem.value]
  if (!order.value || !fits.value || !shown.value) return ''
  const shownFits = shown.value.map((recipe) => fits.value?.get(recipe.id))
  return order.value === 'expiring' ? formatUseSoonStatus(shownFits) : formatFitStatus(shownFits)
})

const statusText = computed(() => {
  if (waiting.value) return 'Checking the pantry…'
  if (term.value && search.searching.value) return 'Searching…'
  const listText =
    shown.value && answered.value
      ? formatListStatus({ term: term.value, shown: shown.value.length, total: total.value, filtered: filtersOn.value > 0 && found.value!.length > 0 })
      : ''
  return [listText, pantryText.value].filter(Boolean).join(' ')
})

const statusTextShown = computed(() => !!statusText.value && !(filterOpen.value && wide.value))
const pantryLinkShown = computed(() => wantsPantry.value && pantryProblem.value === 'empty' && !(filterOpen.value && wide.value))
const clearShown = computed(() => noMatch.value || !!cookbookProblem.value)
const statusRowShown = computed(() => statusTextShown.value || pantryLinkShown.value || clearShown.value)

const householdTags = computed<TagCount[]>(() => (groups.loaded ? groups.tags : countTags(recipes.value ?? [])))
const counted = computed(() => found.value ?? [])
const cookbookCounts = computed(() => countByCookbook(counted.value, applied.value, fits.value))
const tagCounts = computed(() => countByTag(counted.value, applied.value, fits.value, householdTags.value.map((tag) => tag.label)))

const change = (over: Partial<RecipeFilters>) => router.replace({ query: { ...route.query, ...buildFilterQuery({ ...address.value, ...over }) } })
const chooseOrder = (next: ListOrder | null) => router.replace({ query: { ...route.query, sort: next ?? undefined } })
const clearFilters = () => router.replace({ query: { ...route.query, ...buildFilterQuery(noFilters), sort: undefined } })

const isChosenTag = (label: string) => address.value.tags.some((tag) => buildTagKey(tag) === buildTagKey(label))
const toggleTag = (label: string) =>
  change({
    tags: isChosenTag(label)
      ? address.value.tags.filter((tag) => buildTagKey(tag) !== buildTagKey(label))
      : [...address.value.tags, label].slice(0, TAG_FILTER_MAX),
  })
const toggleLiked = (id: string) =>
  change({ liked: applied.value.liked.includes(id) ? applied.value.liked.filter((other) => other !== id) : [...applied.value.liked, id] })

interface Chip {
  key: string
  label: string
  pressed: boolean
  removable: boolean
  press: () => unknown
}

const fullRow = computed(() => desktop.value && !filterOpen.value)

/** The quick filters and what else is chosen; with the panel open, or on a phone, only what is on. */
const chips = computed<Chip[]>(() => {
  const chosen = address.value
  const [topTag] = householdTags.value
  const makeChip = (key: string, label: string, pressed: boolean, press: () => unknown): Chip => ({ key, label, pressed, removable: !fullRow.value, press })
  const makeExtra = (key: string, label: string, press: () => unknown): Chip => ({ key, label, pressed: true, removable: true, press })
  const quick = [
    ...(pantryProblem.value ? [] : [makeChip('make', 'Can make now', chosen.makeNow, () => change({ makeNow: !chosen.makeNow }))]),
    makeChip('time:30', '30 min or less', chosen.time === 30, () => change({ time: chosen.time === 30 ? null : 30 })),
    ...(topTag ? [makeChip(`tag:${buildTagKey(topTag.label)}`, topTag.label, isChosenTag(topTag.label), () => toggleTag(topTag.label))] : []),
    makeChip('never', 'Never cooked', chosen.neverCooked, () => change({ neverCooked: !chosen.neverCooked })),
  ]
  const extras = [
    ...people.value
      .filter((person) => applied.value.liked.includes(person.id))
      .map((person) => makeExtra(`liked:${person.id}`, `Liked by ${person.name}`, () => toggleLiked(person.id))),
    ...(chosen.time === 60 ? [makeExtra('time:60', '1 hr or less', () => change({ time: null }))] : []),
    ...(chosen.cookbook
      ? [makeExtra('cookbook', groups.cookbooks.find((cookbook) => cookbook.id === chosen.cookbook)?.name ?? 'Cookbook', () => change({ cookbook: null }))]
      : []),
    ...chosen.tags
      .filter((tag) => !quick.some((chip) => chip.key === `tag:${buildTagKey(tag)}`))
      .map((tag) =>
        makeExtra(`tag:${buildTagKey(tag)}`, householdTags.value.find((known) => buildTagKey(known.label) === buildTagKey(tag))?.label ?? tag, () => toggleTag(tag)),
      ),
    ...(order.value ? [makeExtra('order', order.value === 'expiring' ? 'Use soon' : 'Fewest to buy', () => chooseOrder(null))] : []),
  ]
  if (!fullRow.value) return [...quick.filter((chip) => chip.pressed), ...extras]
  const all: Chip = { key: 'all', label: `All ${total.value}`, pressed: filtersOn.value === 0, removable: false, press: clearFilters }
  return [all, ...quick, ...extras]
})

const page = ref<HTMLElement | null>(null)

/** Presses a chip; when that takes it away, the focus goes to the chip after it, or to Filters. */
async function pressChip(chip: Chip) {
  const after = chips.value.slice(chips.value.findIndex((other) => other.key === chip.key) + 1).map((other) => other.key)
  await chip.press()
  await nextTick()
  if (chips.value.some((other) => other.key === chip.key)) return
  const next = after.find((key) => chips.value.some((other) => other.key === key))
  const buttons = [...(page.value?.querySelectorAll<HTMLElement>('[data-chip-key]') ?? [])]
  const target = buttons.find((button) => button.dataset.chipKey === next) ?? page.value?.querySelector<HTMLElement>('[data-filter-open]')
  target?.focus()
}

const filterName = computed(() => (filtersOn.value > 0 ? `Filters, ${filtersOn.value} on` : 'Filters'))
const panelDescription = computed(() => (shown.value ? formatRecipeCount(shown.value.length, total.value) : undefined))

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
  if (address.value.tags.some((tag) => buildTagKey(tag) === fromKey))
    await change({ tags: [...new Set(address.value.tags.map((tag) => (buildTagKey(tag) === fromKey ? now.label : tag)))] })
  if (term.value) await search.refresh()
}

function clearAll() {
  draft.value = ''
  clearTimeout(timer)
  committed = ''
  void router.replace({ query: { ...route.query, ...buildFilterQuery(noFilters), q: undefined, sort: undefined } })
}

const asked = ref<{ recipeId: string; title: string; entry: CookLogEntryDetail } | null>(null)
const askOpen = ref(false)
const askProblem = ref<string | null>(null)
useErrorToast(askProblem)

async function askHowItWas(recipeId: string) {
  askProblem.value = null
  filterOpen.value = false
  try {
    const [entry] = await loadCookLog(recipeId)
    if (!entry) return void (await reload())
    asked.value = { recipeId, title: recipes.value?.find((recipe) => recipe.id === recipeId)?.title ?? '', entry }
    askOpen.value = true
  } catch (error) {
    askProblem.value = getFailureMessage(error)
  }
}

async function showSavedVerdicts() {
  const recipeId = asked.value!.recipeId
  await refreshSummary(recipeId).catch(() => undefined)
  await reload()
  if (term.value) await search.refresh()
  await nextTick()
  // The button that opened the panel is gone, so the focus goes to its recipe.
  if (document.activeElement === document.body) page.value?.querySelector<HTMLElement>(`[data-recipe-id="${recipeId}"] [data-recipe-card]`)?.focus()
}
</script>

<template>
  <div ref="page" class="p-4 md:p-6">
    <!-- Two lines when a side panel leaves too little room for one. -->
    <div class="@container">
      <div class="flex flex-wrap items-center gap-x-3 gap-y-2 lg:@min-[40rem]:flex-nowrap">
        <h1 class="text-title font-semibold">Recipes</h1>
        <template v-if="ready">
          <RouterLink
            v-if="!desktop"
            to="/cookbooks"
            class="ml-auto inline-flex min-h-(--kf-target) items-center gap-1.5 font-semibold text-primary no-underline"
            data-cookbooks-link
          >
            <AppIcon name="lucide:library" class="size-5" />Cookbooks
          </RouterLink>
          <AppMenu label="Add a recipe" :items="addItems" class="lg:order-3">
            <template #trigger>
              <AppButton v-if="desktop" label="Add a recipe" icon="lucide:plus" aria-label="Add a recipe" class="shrink-0" data-add-recipe />
              <AppIconButton v-else icon="lucide:plus" label="Add a recipe" variant="primary" full data-add-recipe />
            </template>
          </AppMenu>
          <div class="flex w-full items-center gap-2 lg:order-2 lg:ml-auto lg:w-auto lg:flex-1 lg:justify-end">
            <AppSearchField
              v-model="draft"
              label="Search recipes"
              :placeholder="roomy ? 'Search a name or an ingredient' : 'Search a name'"
              hide-label
              :maxlength="searchMaxLength"
              class="min-w-0 flex-1 lg:max-w-md"
              data-testid="recipe-search"
              @clear="clear"
              @submit="commit"
            />
            <AppButton
              v-if="!desktop"
              variant="secondary"
              icon="lucide:sliders-horizontal"
              class="shrink-0"
              :aria-label="filterName"
              data-filter-open
              @click="filterOpen = true"
            >
              Filters
              <span v-if="filtersOn" aria-hidden="true" class="min-w-5 rounded-full bg-primary px-1 text-center text-xs leading-5 text-(--kf-on-primary)" data-filter-badge>{{ filtersOn }}</span>
            </AppButton>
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
      <div v-if="desktop || chips.length > 0" class="mt-3 flex items-start gap-3 lg:mt-4">
        <div role="group" aria-label="Quick filters" class="flex min-w-0 flex-1 flex-wrap items-center gap-2 lg:min-h-(--kf-control) pointer-coarse:gap-3" data-chip-row>
          <AppToggleChip
            v-for="chip in chips"
            :key="chip.key"
            :label="chip.label"
            :pressed="chip.pressed"
            :removable="chip.removable"
            :data-chip-key="chip.key"
            @toggle="pressChip(chip)"
          />
        </div>
        <AppButton
          v-if="desktop"
          variant="secondary"
          icon="lucide:sliders-horizontal"
          class="shrink-0"
          :aria-label="filterName"
          data-filter-open
          @click="filterOpen = true"
        >
          Filters
          <span v-if="filtersOn" aria-hidden="true" class="min-w-5 rounded-full bg-primary px-1 text-center text-xs leading-5 text-(--kf-on-primary)" data-filter-badge>{{ filtersOn }}</span>
        </AppButton>
      </div>
      <div class="mt-3 space-y-3 lg:mt-4">
        <AppAlert v-if="term && search.fromDevice.value" tone="caution" data-search-on-device>
          Searching the recipes kept on this device.
        </AppAlert>
        <AppAlert v-else-if="fromCache" tone="caution">Showing the recipes saved on this device. You may be offline.</AppAlert>
        <div :class="statusRowShown ? 'flex flex-wrap items-center gap-x-3' : 'sr-only'">
          <p role="status" data-search-status :class="!statusTextShown ? 'sr-only' : noMatch ? '' : 'text-sm text-ink-muted'">{{ statusText }}</p>
          <RouterLink v-if="pantryLinkShown" to="/pantry" class="inline-flex min-h-(--kf-hit) items-center text-sm underline" data-pantry-link
            >Open the pantry</RouterLink
          >
          <AppButton v-if="clearShown" variant="quiet" small label="Clear" aria-label="Clear search and filters" data-clear-filters @click="clearAll" />
        </div>
        <AppAlert v-if="wantsPantry && pantryProblem === 'failed'" title="Could not check the pantry" data-pantry-failed>{{ pantry.message.value }}</AppAlert>
        <AppAlert v-if="term && search.failure.value" title="Could not search your recipes">{{ search.failure.value.message }}</AppAlert>
        <AppAlert v-if="cookbookProblem" data-cookbook-problem>{{ cookbookProblem }}</AppAlert>
        <ul
          v-if="rows && !noMatch"
          class="grid grid-cols-1 max-sm:-mx-4 max-sm:divide-y max-sm:divide-line max-sm:border-t max-sm:border-line sm:grid-cols-[repeat(auto-fill,minmax(13rem,1fr))] sm:gap-x-5.5 sm:gap-y-8"
          data-recipe-list
        >
          <AppLongRows v-slot="{ item: recipe }" :items="rows" :label="(recipe) => recipe.title" :attributes="() => ({ class: 'max-sm:px-4 max-sm:py-3' })" remember="recipes">
            <li :data-recipe-id="recipe.id" class="max-sm:px-4 max-sm:py-3">
              <RecipeCard
                own
                :recipe="recipe"
                :household-id="household.householdId"
                :today="today"
                :people="people"
                :fit-words="getWords(recipe)"
                :use-soon-words="getUseSoonWords(recipe)"
                :have-everything="!fitWordsShown && hasEverything(fits?.get(recipe.id))"
                :asks="online && isAwaitingVerdict(recipe, today)"
                @how-was-it="askHowItWas(recipe.id)"
              />
            </li>
          </AppLongRows>
        </ul>
      </div>
    </template>

    <RecipeFilterSheet
      v-model:open="filterOpen"
      :filters="applied"
      :order="order"
      :searching="!!term"
      :shown="shown?.length ?? null"
      :description="panelDescription"
      :people="people"
      :cookbooks="groups.cookbooks"
      :cookbooks-offline="cookbooksOffline"
      :cookbook-counts="cookbookCounts"
      :tags="householdTags"
      :tag-counts="tagCounts"
      :pantry-problem="pantryProblem && pantryReasons[pantryProblem]"
      :pantry-empty="pantryProblem === 'empty'"
      :rename-notice="renameNotice"
      @change="change"
      @order="chooseOrder"
      @toggle-liked="toggleLiked"
      @toggle-tag="toggleTag"
      @clear-all="clearFilters"
      @renamed="applyTagRename"
    />
    <CookLogDialog
      v-if="asked"
      :key="asked.entry.id"
      v-model:open="askOpen"
      :recipe-id="asked.recipeId"
      :recipe-title="asked.title"
      :scale="formatScaleText(asked.entry.scale)"
      :entry="asked.entry"
      @saved="showSavedVerdicts"
    />
  </div>
</template>
