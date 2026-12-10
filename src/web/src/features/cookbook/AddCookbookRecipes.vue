<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import type { RecipeListItem } from '@/api'
import RecipeThumbnail from '@/features/recipe/photo/RecipeThumbnail.vue'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useRecipeList } from '@/features/recipe/useRecipes'
import { useRecipeSearch } from '@/features/recipe/useRecipeSearch'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { failureMessage } from './cookbookSource'

const props = defineProps<{
  cookbookName: string
  /** The ids of the recipes the cookbook already holds. */
  held: ReadonlySet<string>
  add: (recipe: RecipeListItem) => Promise<boolean>
}>()
const open = defineModel<boolean>('open', { default: false })

const household = useHouseholdStore()
const searchPause = 250
const searchMaxLength = 200

// Only read while the dialog is open, so it always shows the household's recipes as they are now.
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
  draft.value = text.value = ''
  failed.value = null
})

const noTags = ref<string[]>([])
const search = useRecipeSearch(text, noTags)

const all = computed(() => everyRecipe.value?.data.value ?? [])
const rows = computed<RecipeListItem[]>(() => (text.value ? (search.results.value ?? []) : all.value))
const loading = computed(() => (text.value ? search.searching.value && !search.results.value : everyRecipe.value?.status.value === 'loading'))
const loadFailure = computed(() =>
  text.value ? search.failure.value : everyRecipe.value?.status.value === 'failed' ? everyRecipe.value.failure.value : null,
)

const adding = ref<string | null>(null)
const failed = ref<string | null>(null)
const status = ref('')

async function choose(recipe: RecipeListItem) {
  if (adding.value) return
  adding.value = recipe.id
  failed.value = null
  status.value = ''
  const added = await props.add(recipe)
  adding.value = null
  if (added) status.value = `${recipe.title} added to ${props.cookbookName}.`
  else failed.value = `${recipe.title} could not be added.`
}
</script>

<template>
  <AppDialog v-model:open="open" title="Add recipes" :description="`Choose recipes to put in ${cookbookName}.`">
    <div class="space-y-3" data-add-recipes>
      <AppSearchField v-model="draft" label="Search recipes" :maxlength="searchMaxLength" data-testid="add-recipes-search" @clear="draft = ''" />
      <p role="status" class="text-sm text-ink-muted" data-add-status>{{ status }}</p>
      <AppAlert v-if="failed">{{ failed }}</AppAlert>
      <AppAlert v-if="loadFailure">{{ failureMessage(loadFailure) }}</AppAlert>
      <p v-else-if="loading" class="text-ink-muted">Loading recipes…</p>
      <p v-else-if="rows.length === 0" class="text-ink-muted">{{ text ? 'No recipes match that search.' : 'There are no recipes to add yet.' }}</p>
      <ul v-else class="grid gap-2" data-add-list>
        <li
          v-for="recipe in rows"
          :key="recipe.id"
          class="flex items-center gap-2 rounded-lg border border-line bg-surface p-2"
          data-add-row
          :data-recipe-id="recipe.id"
        >
          <RecipeThumbnail :household-id="household.householdId" :recipe-id="recipe.id" :photo="recipe.photo" />
          <span class="min-w-0 flex-1 break-words font-semibold">{{ recipe.title }}</span>
          <AppButton
            v-if="held.has(recipe.id)"
            variant="quiet"
            label="Added"
            disabled
            :aria-label="`${recipe.title} is already in ${cookbookName}`"
            data-recipe-added
          />
          <AppButton
            v-else
            variant="secondary"
            label="Add"
            :loading="adding === recipe.id"
            :aria-label="`Add ${recipe.title} to ${cookbookName}`"
            data-recipe-add
            @click="choose(recipe)"
          />
        </li>
      </ul>
    </div>
    <template #actions>
      <AppButton label="Done" @click="open = false" />
    </template>
  </AppDialog>
</template>
