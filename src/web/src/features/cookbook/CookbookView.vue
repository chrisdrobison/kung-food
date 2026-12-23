<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import type { RecipeListItem } from '@/api'
import { getTodayDate } from '@/features/planning/weekDates'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { checkModelAvailable } from '@/features/models/modelUsageSource'
import RecipeCard from '@/features/recipe/RecipeCard.vue'
import { toFailure } from '@/features/recipe/recipeSource'
import { useMediaQuery } from '@/layout/useMediaQuery'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import AddCookbookRecipes from './AddCookbookRecipes.vue'
import CookbookFormDialog from './CookbookFormDialog.vue'
import CookbookOrderList from './CookbookOrderList.vue'
import CookbookSectionDialog from './CookbookSectionDialog.vue'
import CookbookSections from './CookbookSections.vue'
import FindDuplicatesSheet from './FindDuplicatesSheet.vue'
import MoveToSectionDialog from './MoveToSectionDialog.vue'
import SuggestSectionsSheet from './SuggestSectionsSheet.vue'
import SuggestTagsSheet from './SuggestTagsSheet.vue'
import { type CookbookContents, deleteCookbookOf, getFailureMessage } from './cookbookSource'
import CookbookActivityButton from '@/features/cookbookActivity/CookbookActivityButton.vue'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import CookbookShareDialog from '@/features/cookbookSharing/CookbookShareDialog.vue'
import { useCookbookRecipes } from './useCookbookRecipes'

const props = defineProps<{ cookbook: CookbookContents }>()

const router = useRouter()
const toast = useAppToast()
const household = useHouseholdStore()
const wide = useMediaQuery('(min-width: 64rem)')
const today = getTodayDate()
const activity = useCookbookActivity()

const name = ref(props.cookbook.name)
const description = ref(props.cookbook.description)
const {
  layout,
  recipes,
  ids,
  saveState,
  problem,
  announcement,
  drop,
  step,
  dropSection,
  stepSection,
  moveTo,
  remove,
  add,
  addSection,
  renameSection,
  removeSection,
  suggestSections,
  findDuplicates,
  acceptSections,
  suggestTags,
  acceptTags,
  sectionOf,
} = useCookbookRecipes(props.cookbook.id, () => name.value, props.cookbook)
useErrorToast(problem)

const root = ref<HTMLElement | null>(null)
const heading = ref<HTMLElement | null>(null)
const editing = ref(false)
const adding = ref(false)
const ordering = ref(false)
const sharing = ref(false)
const deleting = ref(false)
const deleteWorking = ref(false)
const deleteProblem = ref<string | null>(null)
useErrorToast(deleteProblem)
const newSection = ref(false)
const renaming = ref<{ id: string; name: string } | null>(null)
const renameOpen = ref(false)
const removingSection = ref<{ id: string; name: string } | null>(null)
const removedName = ref('')
const removeWorking = ref(false)
const removeProblem = ref<string | null>(null)
useErrorToast(removeProblem)
const moving = ref<RecipeListItem | null>(null)
const suggesting = ref(false)
const finding = ref(false)
const tagging = ref(false)
const modelOffered = ref(false)

void checkModelAvailable().then((offered) => (modelOffered.value = offered))

const menu = computed<MenuItem[]>(() => {
  const items: MenuItem[] = [
    { label: 'Edit name and description', icon: 'lucide:pencil', data: { 'data-cookbook-edit': '' }, onSelect: () => (editing.value = true) },
  ]
  items.push({ label: 'New section', icon: 'lucide:list-plus', data: { 'data-section-new': '' }, onSelect: () => (newSection.value = true) })
  if (modelOffered.value && layout.value.loose.length >= 2)
    items.push({ label: 'Suggest sections', icon: 'lucide:sparkles', data: { 'data-sections-suggest': '' }, onSelect: () => (suggesting.value = true) })
  if (modelOffered.value && recipes.value.length >= 1)
    items.push({ label: 'Suggest tags', icon: 'lucide:tags', data: { 'data-tags-suggest': '' }, onSelect: () => (tagging.value = true) })
  if (recipes.value.length >= 2)
    items.push({ label: 'Find duplicates', icon: 'lucide:copy', data: { 'data-duplicates-find': '' }, onSelect: () => (finding.value = true) })
  if (recipes.value.length > 1 || layout.value.sections.length > 0)
    items.push({ label: 'Change order', icon: 'lucide:arrow-up-down', data: { 'data-cookbook-order': '' }, onSelect: startOrdering })
  items.push({ label: 'Share', icon: 'lucide:share-2', data: { 'data-cookbook-share-open': '' }, onSelect: () => (sharing.value = true) })
  if (recipes.value.length > 0)
    items.push({
      label: 'Print',
      icon: 'lucide:printer',
      data: { 'data-cookbook-print': '' },
      onSelect: () => window.open(`/api/households/${household.householdId}/cookbooks/${props.cookbook.id}/print`, '_blank'),
    })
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

function applySavedDetails(saved: { name: string; description: string | null }) {
  name.value = saved.name
  description.value = saved.description
}

const buildRecipeMenu = (recipe: RecipeListItem): MenuItem[] => [
  ...(layout.value.sections.length > 0
    ? [{ label: 'Move to section', icon: 'lucide:arrow-right-left' as const, data: { 'data-recipe-move': '' }, onSelect: () => (moving.value = recipe) }]
    : []),
  {
    label: 'Remove from cookbook',
    icon: 'lucide:x',
    data: { 'data-recipe-remove': '' },
    onSelect: () => removeRecipeAndMoveFocus(recipe.id, recipes.value.findIndex((r) => r.id === recipe.id)),
  },
]

const buildSectionMenu = (section: { id: string; name: string }): MenuItem[] => [
  { label: 'Rename section', icon: 'lucide:pencil', data: { 'data-section-rename': '' }, onSelect: () => startRename(section) },
  {
    label: 'Remove section',
    icon: 'lucide:trash-2',
    danger: true,
    data: { 'data-section-remove': '' },
    onSelect: () => {
      removeProblem.value = null
      removedName.value = section.name
      removingSection.value = section
    },
  },
]

const madeSection = ref<string | null>(null)

const findMadeSectionHeading = () => root.value?.querySelector<HTMLElement>(`[data-section-id="${madeSection.value}"]`)

async function makeSection(typed: string) {
  madeSection.value = await addSection(typed)
}

function startRename(section: { id: string; name: string }) {
  renaming.value = section
  renameOpen.value = true
}

async function dropSectionAndRecipes() {
  const section = removingSection.value
  if (!section) return
  removeWorking.value = true
  removeProblem.value = null
  try {
    await removeSection(section.id)
    removingSection.value = null
    await nextTick()
    heading.value?.focus()
  } catch (error) {
    removeProblem.value = getFailureMessage(toFailure(error))
  } finally {
    removeWorking.value = false
  }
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

async function removeRecipeAndMoveFocus(id: string, at: number) {
  const next = recipes.value[at + 1] ?? recipes.value[at - 1]
  if (!(await remove(id))) return
  await nextTick()
  const target = next ? root.value?.querySelector<HTMLElement>(`[data-recipe-id="${next.id}"] [data-recipe-menu]`) : null
  ;(target ?? root.value?.querySelector<HTMLElement>('[data-add-recipes-open]'))?.focus()
}

async function deleteCookbook() {
  deleteWorking.value = true
  deleteProblem.value = null
  try {
    await deleteCookbookOf(props.cookbook.id)
    toast.say(`“${name.value}” was deleted. Its recipes are kept.`)
    deleting.value = false
    await router.replace({ name: 'cookbooks' })
  } catch (error) {
    deleteProblem.value = getFailureMessage(toFailure(error))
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
        <h1 ref="heading" tabindex="-1" class="min-w-0 text-title font-semibold break-words outline-none" data-cookbook-name>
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
      <h1 ref="heading" tabindex="-1" class="min-w-0 text-title font-semibold break-words outline-none" data-cookbook-name>Order of {{ name }}</h1>
      <AppButton label="Done" data-order-done @click="stopOrdering" />
    </div>

    <div class="mt-4 flex flex-col gap-3">
      <p role="status" class="text-sm text-ink-muted empty:sr-only" data-cookbook-saved>{{ saveState === 'saving' ? 'Saving…' : saveState === 'saved' ? 'Saved' : '' }}</p>
      <p class="sr-only" role="status" aria-live="polite" data-cookbook-announcement>{{ announcement }}</p>

      <CookbookOrderList
        v-if="ordering"
        :layout="layout"
        :step="step"
        :step-section="stepSection"
        @drop="drop"
        @drop-section="dropSection"
      />
      <CookbookSections v-else :layout="layout">
        <template #recipe="{ recipe }">
          <li :data-recipe-id="recipe.id" data-cookbook-recipe>
            <RecipeCard :recipe="recipe" :household-id="household.householdId" :today="today">
              <template #menu>
                <AppMenu :label="`More for ${recipe.title}`" :items="buildRecipeMenu(recipe)">
                  <template #trigger><AppIconButton icon="lucide:ellipsis" :label="`More for ${recipe.title}`" data-recipe-menu /></template>
                </AppMenu>
              </template>
            </RecipeCard>
          </li>
        </template>
        <template #section-menu="{ section }">
          <AppMenu :label="`More for ${section.name}`" :items="buildSectionMenu(section)" />
        </template>
      </CookbookSections>
    </div>

    <CookbookFormDialog v-model:open="editing" :cookbook="{ id: cookbook.id, name, description }" @saved="applySavedDetails" />
    <AddCookbookRecipes v-model:open="adding" :cookbook-name="name" :held="ids" :add="add" />
    <CookbookShareDialog v-model:open="sharing" :cookbook-id="cookbook.id" />
    <CookbookSectionDialog
      v-model:open="newSection"
      :submit="makeSection"
      :focus-after="findMadeSectionHeading"
    />
    <SuggestSectionsSheet
      v-model:open="suggesting"
      :suggest="suggestSections"
      :accept="acceptSections"
      :focus-after="(id) => root?.querySelector<HTMLElement>(`[data-section-id='${id}']`)"
    />
    <SuggestTagsSheet v-model:open="tagging" :suggest="suggestTags" :accept="acceptTags" />
    <FindDuplicatesSheet v-model:open="finding" :find="findDuplicates" :remove="remove" />
    <CookbookSectionDialog v-model:open="renameOpen" :section="renaming" :submit="(typed) => renameSection(renaming!.id, typed)" />
    <AppDialog :open="removingSection !== null" title="Remove this section?" @update:open="!$event && (removingSection = null)">
      <div class="space-y-3">
        <p data-section-remove-warning>“{{ removedName }}” is removed. Its recipes stay in the cookbook.</p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="removeWorking" @click="removingSection = null" />
        <AppButton variant="danger" label="Remove section" :loading="removeWorking" data-section-remove-confirm @click="dropSectionAndRecipes" />
      </template>
    </AppDialog>
    <MoveToSectionDialog
      :recipe="moving"
      :sections="layout.sections"
      :current="moving ? (sectionOf(moving.id)?.id ?? null) : null"
      :focus-after="(id) => root?.querySelector<HTMLElement>(`[data-recipe-id='${id}'] [data-recipe-menu]`)"
      @move="moveTo"
      @close="moving = null"
    />
    <AppDialog v-model:open="deleting" title="Delete this cookbook?">
      <div class="space-y-3">
        <p data-delete-warning>“{{ name }}” is deleted. Its recipes are kept.</p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="deleteWorking" @click="deleting = false" />
        <AppButton variant="danger" label="Delete cookbook" :loading="deleteWorking" @click="deleteCookbook" />
      </template>
    </AppDialog>
  </div>
</template>
