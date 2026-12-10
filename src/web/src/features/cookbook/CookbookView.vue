<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { moveDelta } from '@/features/recipe/editor/useEditorMoves'
import RecipeThumbnail from '@/features/recipe/photo/RecipeThumbnail.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppSortable from '@/ui/AppSortable.vue'
import { type SortMove, sortItem } from '@/ui/sortable'
import AddCookbookRecipes from './AddCookbookRecipes.vue'
import CookbookFormDialog from './CookbookFormDialog.vue'
import { leaveCookbookNotice } from './cookbookNotice'
import { type CookbookContents, deleteCookbookOf, failureMessage, recipeCount } from './cookbookSource'
import { failureOf } from '@/features/recipe/recipeSource'
import { useCookbookRecipes } from './useCookbookRecipes'

const props = defineProps<{ cookbook: CookbookContents }>()

const router = useRouter()
const household = useHouseholdStore()

const name = ref(props.cookbook.name)
const description = ref(props.cookbook.description)
const { recipes, ids, saveState, problem, announcement, drop, step, remove, add } = useCookbookRecipes(
  props.cookbook.id,
  () => name.value,
  props.cookbook.recipes,
)

const root = ref<HTMLElement | null>(null)
const editing = ref(false)
const adding = ref(false)
const deleting = ref(false)
const deleteWorking = ref(false)
const deleteProblem = ref<string | null>(null)

const count = computed(() => recipeCount(recipes.value.length))

function edited(saved: { name: string; description: string | null }) {
  name.value = saved.name
  description.value = saved.description
}

function keydown(event: KeyboardEvent, id: string) {
  const delta = moveDelta(event)
  if (delta === null) return
  event.preventDefault()
  const handle = event.currentTarget as HTMLElement | null
  if (step(id, delta)) void nextTick(() => root.value?.querySelector<HTMLElement>(`[data-sort-id="${id}"] [data-sort-handle]`)?.focus())
  else handle?.focus()
}

function dropped(move: SortMove) {
  drop(move.id, move.index)
}

async function take(id: string, at: number) {
  const next = recipes.value[at + 1] ?? recipes.value[at - 1]
  if (!(await remove(id))) return
  await nextTick()
  const target = next ? root.value?.querySelector<HTMLElement>(`[data-sort-id="${next.id}"] [data-recipe-remove]`) : null
  ;(target ?? root.value?.querySelector<HTMLElement>('[data-add-recipes-open]'))?.focus()
}

async function destroy() {
  deleteWorking.value = true
  deleteProblem.value = null
  try {
    await deleteCookbookOf(props.cookbook.id)
    leaveCookbookNotice(`“${name.value}” was deleted. Its recipes are still in your recipe list.`)
    deleting.value = false
    await router.replace({ name: 'cookbooks' })
  } catch (error) {
    deleteProblem.value = failureMessage(failureOf(error))
  } finally {
    deleteWorking.value = false
  }
}
</script>

<template>
  <div ref="root" class="p-4 md:p-6" data-cookbook>
    <RouterLink to="/cookbooks" class="inline-flex min-h-11 items-center underline">All cookbooks</RouterLink>
    <div class="flex flex-wrap items-start justify-between gap-3">
      <div class="min-w-0">
        <h1 class="text-2xl font-semibold break-words" data-cookbook-name>{{ name }}</h1>
        <p v-if="description" class="mt-1 break-words whitespace-pre-line text-ink-muted" data-cookbook-description>{{ description }}</p>
        <p class="mt-1 text-sm text-ink-muted" data-cookbook-count>{{ count }}</p>
      </div>
      <div class="flex items-start gap-2">
        <AppButton variant="secondary" label="Edit" data-cookbook-edit @click="editing = true" />
        <AppButton variant="quiet" label="Delete" data-cookbook-delete @click="((deleteProblem = null), (deleting = true))" />
      </div>
    </div>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />

    <div class="mt-4 space-y-3 sm:max-w-xl">
      <div class="flex items-center gap-3">
        <AppButton variant="secondary" label="Add recipes" data-add-recipes-open @click="adding = true" />
        <p role="status" class="text-sm text-ink-muted" data-cookbook-saved>
          {{ saveState === 'saving' ? 'Saving…' : saveState === 'saved' ? 'Saved' : '' }}
        </p>
      </div>
      <AppAlert v-if="problem" data-cookbook-problem>{{ problem }}</AppAlert>
      <p class="sr-only" role="status" aria-live="polite" data-cookbook-announcement>{{ announcement }}</p>

      <p v-if="recipes.length === 0" class="text-ink-muted" data-cookbook-empty>
        This cookbook has no recipes yet. Use Add recipes to put some in it.
      </p>
      <AppSortable v-else tag="ul" kind="cookbook-recipe" list-id="cookbook-recipes" class="grid gap-3" data-recipe-list @move="dropped">
        <li
          v-for="(recipe, at) in recipes"
          :key="recipe.id"
          v-bind="sortItem('cookbook-recipe', recipe.id)"
          class="flex items-center gap-1 rounded-lg border border-line bg-surface p-1"
          data-cookbook-recipe
        >
          <AppDragHandle
            kind="cookbook-recipe"
            :aria-label="`Move ${recipe.title}, position ${at + 1} of ${recipes.length}. Press Alt with the up or down arrow to move it.`"
            @keydown="keydown($event, recipe.id)"
          />
          <RouterLink :to="`/recipes/${recipe.id}`" class="flex min-h-11 min-w-0 flex-1 items-center gap-3 p-2 text-lg font-semibold">
            <RecipeThumbnail :household-id="household.householdId" :recipe-id="recipe.id" :photo="recipe.photo" />
            <span class="min-w-0">
              <span class="block break-words">{{ recipe.title }}</span>
              <span v-if="recipe.tags?.length" data-row-tags class="block break-words text-sm font-normal text-ink-muted">{{
                recipe.tags.join(', ')
              }}</span>
            </span>
          </RouterLink>
          <AppButton
            variant="quiet"
            icon="lucide:x"
            :aria-label="`Remove ${recipe.title} from ${name}`"
            data-recipe-remove
            @click="take(recipe.id, at)"
          />
        </li>
      </AppSortable>
    </div>

    <CookbookFormDialog v-model:open="editing" :cookbook="{ id: cookbook.id, name, description }" @saved="edited" />
    <AddCookbookRecipes v-model:open="adding" :cookbook-name="name" :held="ids" :add="add" />
    <AppDialog v-model:open="deleting" title="Delete this cookbook?">
      <div class="space-y-3">
        <p data-delete-warning>This deletes the cookbook “{{ name }}”. The recipes in it are kept.</p>
        <AppAlert v-if="deleteProblem">{{ deleteProblem }}</AppAlert>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="deleteWorking" @click="deleting = false" />
        <AppButton variant="danger" label="Delete cookbook" :loading="deleteWorking" @click="destroy" />
      </template>
    </AppDialog>
  </div>
</template>
