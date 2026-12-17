<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { todayLocal } from '@/features/cookLog/cookLog'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeCard from '@/features/recipe/RecipeCard.vue'
import { failureOf } from '@/features/recipe/recipeSource'
import { useMediaQuery } from '@/layout/useMediaQuery'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AddCookbookRecipes from './AddCookbookRecipes.vue'
import CookbookFormDialog from './CookbookFormDialog.vue'
import CookbookOrderList from './CookbookOrderList.vue'
import { leaveCookbookNotice } from './cookbookNotice'
import { type CookbookContents, deleteCookbookOf, failureMessage } from './cookbookSource'
import CookbookActivityButton from '@/features/cookbookActivity/CookbookActivityButton.vue'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import CookbookShareDialog from '@/features/cookbookSharing/CookbookShareDialog.vue'
import { useCookbookRecipes } from './useCookbookRecipes'

const props = defineProps<{ cookbook: CookbookContents }>()

const router = useRouter()
const household = useHouseholdStore()
const wide = useMediaQuery('(min-width: 64rem)')
const today = todayLocal()
const activity = useCookbookActivity()

const name = ref(props.cookbook.name)
const description = ref(props.cookbook.description)
const { recipes, ids, saveState, problem, announcement, drop, step, remove, add } = useCookbookRecipes(
  props.cookbook.id,
  () => name.value,
  props.cookbook.recipes,
)

const root = ref<HTMLElement | null>(null)
const heading = ref<HTMLElement | null>(null)
const editing = ref(false)
const adding = ref(false)
const ordering = ref(false)
const sharing = ref(false)
const deleting = ref(false)
const deleteWorking = ref(false)
const deleteProblem = ref<string | null>(null)

const menu = computed<MenuItem[]>(() => {
  const items: MenuItem[] = [
    { label: 'Edit name and description', icon: 'lucide:pencil', data: { 'data-cookbook-edit': '' }, onSelect: () => (editing.value = true) },
  ]
  if (recipes.value.length > 1)
    items.push({ label: 'Change order', icon: 'lucide:arrow-up-down', data: { 'data-cookbook-order': '' }, onSelect: startOrdering })
  items.push({ label: 'Share', icon: 'lucide:share-2', data: { 'data-cookbook-share-open': '' }, onSelect: () => (sharing.value = true) })
  items.push({
    label: 'Delete cookbook',
    icon: 'lucide:trash-2',
    danger: true,
    data: { 'data-cookbook-delete': '' },
    onSelect: () => {
      deleteProblem.value = null
      deleting.value = true
    },
  })
  return items
})

function edited(saved: { name: string; description: string | null }) {
  name.value = saved.name
  description.value = saved.description
}

async function startOrdering() {
  ordering.value = true
  await nextTick()
  heading.value?.focus()
}

async function stopOrdering() {
  ordering.value = false
  await nextTick()
  root.value?.querySelector<HTMLElement>('button[aria-label="More for this cookbook"]')?.focus()
}

async function take(id: string, at: number) {
  const next = recipes.value[at + 1] ?? recipes.value[at - 1]
  if (!(await remove(id))) return
  await nextTick()
  const target = next ? root.value?.querySelector<HTMLElement>(`[data-recipe-id="${next.id}"] [data-recipe-menu]`) : null
  ;(target ?? root.value?.querySelector<HTMLElement>('[data-add-recipes-open]'))?.focus()
}

async function destroy() {
  deleteWorking.value = true
  deleteProblem.value = null
  try {
    await deleteCookbookOf(props.cookbook.id)
    leaveCookbookNotice(`“${name.value}” was deleted. Its recipes are kept.`)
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
    <template v-if="!ordering">
      <RouterLink to="/cookbooks" class="inline-flex min-h-(--kf-target) items-center gap-1 text-sm text-ink-muted underline">
        <AppIcon name="lucide:chevron-left" class="size-4" aria-hidden="true" />Cookbooks
      </RouterLink>
      <div class="flex items-center justify-between gap-3">
        <h1 ref="heading" tabindex="-1" class="min-w-0 text-2xl font-semibold break-words outline-none" data-cookbook-name>
          {{ name }} <span class="ml-1 text-lg font-normal text-ink-muted" data-cookbook-count>{{ recipes.length }}</span>
        </h1>
        <div class="flex shrink-0 items-center gap-2">
          <AppButton v-if="wide" label="Add recipes" icon="lucide:plus" data-add-recipes-open @click="adding = true" />
          <AppIconButton v-else icon="lucide:plus" label="Add recipes" variant="primary" full data-add-recipes-open @click="adding = true" />
          <AppMenu label="More for this cookbook" :items="menu" />
        </div>
      </div>
      <p v-if="description" class="mt-1 break-words whitespace-pre-line text-ink-muted" data-cookbook-description>{{ description }}</p>
      <CookbookActivityButton v-if="activity.has(cookbook.id)" class="mt-2" :cookbook-id="cookbook.id" :recipe-to="(id) => `/recipes/${id}`" />
    </template>
    <div v-else class="flex items-center justify-between gap-3">
      <h1 ref="heading" tabindex="-1" class="min-w-0 text-2xl font-semibold break-words outline-none" data-cookbook-name>Order of {{ name }}</h1>
      <AppButton label="Done" data-order-done @click="stopOrdering" />
    </div>

    <div class="mt-4 flex flex-col gap-3">
      <p role="status" class="text-sm text-ink-muted empty:sr-only" data-cookbook-saved>{{ saveState === 'saving' ? 'Saving…' : saveState === 'saved' ? 'Saved' : '' }}</p>
      <AppAlert v-if="problem" class="sm:max-w-xl" data-cookbook-problem>{{ problem }}</AppAlert>
      <p class="sr-only" role="status" aria-live="polite" data-cookbook-announcement>{{ announcement }}</p>

      <CookbookOrderList v-if="ordering" :recipes="recipes" :step="step" @drop="drop" />
      <ul
        v-else
        class="grid grid-cols-1 gap-x-4 gap-y-3 sm:grid-cols-[repeat(auto-fill,minmax(13rem,1fr))] sm:gap-y-6"
        data-recipe-list
      >
        <li v-for="(recipe, at) in recipes" :key="recipe.id" :data-recipe-id="recipe.id" data-cookbook-recipe>
          <RecipeCard :recipe="recipe" :household-id="household.householdId" :today="today">
            <template #menu>
              <AppMenu
                :label="`More for ${recipe.title}`"
                :items="[{ label: 'Remove from cookbook', icon: 'lucide:x', data: { 'data-recipe-remove': '' }, onSelect: () => take(recipe.id, at) }]"
              >
                <template #trigger><AppIconButton icon="lucide:ellipsis" :label="`More for ${recipe.title}`" data-recipe-menu /></template>
              </AppMenu>
            </template>
          </RecipeCard>
        </li>
      </ul>
    </div>

    <CookbookFormDialog v-model:open="editing" :cookbook="{ id: cookbook.id, name, description }" @saved="edited" />
    <AddCookbookRecipes v-model:open="adding" :cookbook-name="name" :held="ids" :add="add" />
    <CookbookShareDialog v-model:open="sharing" :cookbook-id="cookbook.id" />
    <AppDialog v-model:open="deleting" title="Delete this cookbook?">
      <div class="space-y-3">
        <p data-delete-warning>“{{ name }}” is deleted. Its recipes are kept.</p>
        <AppAlert v-if="deleteProblem">{{ deleteProblem }}</AppAlert>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="deleteWorking" @click="deleting = false" />
        <AppButton variant="danger" label="Delete cookbook" :loading="deleteWorking" @click="destroy" />
      </template>
    </AppDialog>
  </div>
</template>
