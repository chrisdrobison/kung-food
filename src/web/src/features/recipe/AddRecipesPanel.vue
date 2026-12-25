<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import type { RecipeListItem } from '@/api'
import { getTodayDate } from '@/features/planning/weekDates'
import RecipeThumbnail from './photo/RecipeThumbnail.vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { formatRecipeLine } from './recipeLine'
import { useRecipeList } from './useRecipes'
import { useRecipeSearch } from './useRecipeSearch'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppLongRows from '@/ui/AppLongRows.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import type { Failure } from './recipeSource'

/** Every recipe of the household, each with a button that adds it to a cookbook or a menu, or takes it out, at once. */
const props = defineProps<{
  title: string
  /** The name of what the recipes go into. */
  into: string
  /** The ids of the recipes it holds. */
  held: ReadonlySet<string>
  add: (recipe: RecipeListItem) => Promise<boolean>
  /** Whether `add` itself says why a recipe was not added. */
  addTellsWhy?: boolean
  /** Takes the recipe out and offers Undo. */
  takeOut: (recipeId: string) => Promise<boolean>
  /** What to say when the recipes cannot be read for want of a connection. */
  offline: string
  disabled?: boolean
}>()
const open = defineModel<boolean>('open', { default: false })

const household = useHouseholdStore()
const today = getTodayDate()
const searchPause = 250
const searchMaxLength = 200

// Only read while the panel is open, so it always shows the household's recipes as they are now.
const everyRecipe = shallowRef<ReturnType<typeof useRecipeList> | null>(null)
watch(
  open,
  (now) => {
    if (now) everyRecipe.value = useRecipeList()
  },
  { immediate: true },
)

const draft = ref('')
const text = ref('')
let timer: ReturnType<typeof setTimeout> | undefined
watch(draft, (next) => {
  clearTimeout(timer)
  timer = setTimeout(() => (text.value = next.trim()), searchPause)
})
onBeforeUnmount(() => clearTimeout(timer))
watch(open, (now) => {
  if (now) return
  clearTimeout(timer)
  draft.value = text.value = status.value = ''
  failed.value = null
})

const search = useRecipeSearch(text)

const all = computed(() => everyRecipe.value?.data.value ?? [])
const rows = computed<RecipeListItem[]>(() => (text.value ? (search.results.value ?? []) : all.value))
const loading = computed(() => (text.value ? search.searching.value && !search.results.value : everyRecipe.value?.status.value === 'loading'))
const loadFailure = computed(() =>
  text.value ? search.failure.value : everyRecipe.value?.status.value === 'failed' ? everyRecipe.value.failure.value : null,
)

const describeFailure = (failure: Failure) => (failure.kind === 'unreachable' ? props.offline : failure.message)

const busy = ref(new Set<string>())
const failed = ref<string | null>(null)
useErrorToast(failed)
const status = ref('')

const describeTime = (recipe: RecipeListItem) =>
  formatRecipeLine(recipe.totalMinutes == null ? undefined : Number(recipe.totalMinutes), undefined, today, false)

let lastPressed: HTMLElement | null = null

/** Focuses the pressed button again, which lost focus while it was switched off, unless the member has moved on. */
async function keepFocusOn(button: HTMLElement) {
  await nextTick()
  const active = document.activeElement
  if (!active || active.contains(button)) button.focus({ preventScroll: true })
}

async function toggle(recipe: RecipeListItem, event: MouseEvent) {
  if (busy.value.has(recipe.id)) return
  const button = event.currentTarget as HTMLElement
  const focused = document.activeElement === button
  lastPressed = button
  busy.value.add(recipe.id)
  failed.value = null
  status.value = ''
  if (props.held.has(recipe.id)) await props.takeOut(recipe.id)
  else if (await props.add(recipe)) status.value = `${recipe.title} added to ${props.into}.`
  else if (!props.addTellsWhy) failed.value = `${recipe.title} could not be added.`
  busy.value.delete(recipe.id)
  if (focused && lastPressed === button) await keepFocusOn(button)
}
</script>

<template>
  <AppSidePanel v-model:open="open" beside :title="title">
    <div class="space-y-3" data-add-recipes>
      <AppSearchField v-model="draft" label="Search your recipes" hide-label placeholder="Search your recipes" :maxlength="searchMaxLength" data-testid="add-recipes-search" @clear="draft = ''" />
      <p role="status" class="sr-only" data-add-status>{{ status }}</p>
      <AppAlert v-if="loadFailure">{{ describeFailure(loadFailure) }}</AppAlert>
      <p v-else-if="loading" class="text-ink-muted">Loading recipes…</p>
      <p v-else-if="rows.length === 0 && text" class="text-ink-muted">No recipes match that search.</p>
      <ul v-else-if="rows.length > 0" class="divide-y divide-line border-y border-line" data-add-list>
        <AppLongRows v-slot="{ item: recipe }" :items="rows" :label="(recipe) => recipe.title">
          <li class="flex min-h-17 items-center gap-3 py-2" data-add-row :data-recipe-id="recipe.id">
            <RecipeThumbnail class="h-11.5! w-13.5!" :household-id="household.householdId" :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" />
            <span class="min-w-0 flex-1 leading-tight">
              <span class="block font-semibold [overflow-wrap:anywhere]">{{ recipe.title }}</span>
              <span v-if="describeTime(recipe)" class="block text-sm text-ink-muted">{{ describeTime(recipe) }}</span>
            </span>
            <AppIconButton
              full
              :variant="held.has(recipe.id) ? 'primary' : 'secondary'"
              :icon="held.has(recipe.id) ? 'lucide:check' : 'lucide:plus'"
              class="shrink-0 rounded-full!"
              :label="held.has(recipe.id) ? `Take out ${recipe.title}` : `Add ${recipe.title}`"
              :loading="busy.has(recipe.id)"
              :disabled="disabled"
              v-bind="held.has(recipe.id) ? { 'data-recipe-added': '' } : { 'data-recipe-add': '' }"
              @click="toggle(recipe, $event)"
            />
          </li>
        </AppLongRows>
      </ul>
    </div>
    <template #foot>
      <AppButton class="flex-1" label="Done" data-add-done @click="open = false" />
    </template>
  </AppSidePanel>
</template>
