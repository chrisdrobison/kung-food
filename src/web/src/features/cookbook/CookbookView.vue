<script setup lang="ts">
import { computed, nextTick, onMounted, ref, shallowRef, watch } from 'vue'
import { useRouter } from 'vue-router'
import { getTodayDate } from '@/features/planning/weekDates'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { checkModelAvailable } from '@/features/models/modelUsageSource'
import AddRecipesPanel from '@/features/recipe/AddRecipesPanel.vue'
import RecipeCard from '@/features/recipe/RecipeCard.vue'
import { toFailure } from '@/features/recipe/recipeSource'
import { useCookbooksAndTagsStore } from '@/features/recipe/useCookbooksAndTagsStore'
import type { Delta } from '@/features/recipe/editor/moves'
import { listPeople } from '@/features/recipe/verdicts'
import CookbookActivityButton from '@/features/cookbookActivity/CookbookActivityButton.vue'
import CookbookActivityPanel from '@/features/cookbookActivity/CookbookActivityPanel.vue'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import CookbookSharePanel from '@/features/cookbookSharing/CookbookSharePanel.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'
import CookbookFormPanel from './CookbookFormPanel.vue'
import CookbookHeader from './CookbookHeader.vue'
import CookbookOrderList from './CookbookOrderList.vue'
import CookbookRecipePanel from './CookbookRecipePanel.vue'
import CookbookSections from './CookbookSections.vue'
import FindDuplicatesSheet from './FindDuplicatesSheet.vue'
import SectionNameField from './SectionNameField.vue'
import SuggestSectionsSheet from './SuggestSectionsSheet.vue'
import SuggestTagsSheet from './SuggestTagsSheet.vue'
import { type CookbookContents, deleteCookbookOf, getFailureMessage, needsConnection } from './cookbookSource'
import { useCookbookRecipes } from './useCookbookRecipes'
import { isFocusLost, useRecipePanelOfCookbook } from './useRecipePanelOfCookbook'

const props = defineProps<{ cookbook: CookbookContents }>()

const router = useRouter()
const toast = useAppToast()
const household = useHouseholdStore()
const groups = useCookbooksAndTagsStore()
const wide = useMediaQuery('(min-width: 64rem)')
const beside = useMediaQuery('(min-width: 80rem)')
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
  takeOut,
  add,
  addSection,
  renameSection,
  removeSection,
  setCover,
  setDifferent,
  suggestSections,
  findDuplicates,
  acceptSections,
  suggestTags,
  acceptTags,
  sectionOf,
} = useCookbookRecipes(props.cookbook.id, () => name.value, props.cookbook)
useErrorToast(problem)

/** What the household's list of cookbooks knows and the cookbook's own answer does not: its colour, cover and who has it. */
// A list that could not be read again is empty, so the last answer for this cookbook stays.
const found = computed(() => groups.cookbooks.find((cookbook) => cookbook.id === props.cookbook.id))
const listed = shallowRef(found.value)
watch(found, (now) => (listed.value = now ?? listed.value))
const people = computed(() => listPeople(recipes.value))

onMounted(() => {
  void household.resolve()
  void groups.refresh(true)
})

const root = ref<HTMLElement | null>(null)
const ordering = ref(false)
const deleting = ref(false)
const deleteWorking = ref(false)
const deleteProblem = ref<string | null>(null)
useErrorToast(deleteProblem)
const modelOffered = ref(false)

void checkModelAvailable().then((offered) => (modelOffered.value = offered))

type Panel = 'add' | 'edit' | 'share' | 'suggest' | 'tags' | 'duplicates' | 'recipe' | 'news'
/** The one side panel that is open. */
const panel = ref<Panel | null>(null)

const bindPanel = (kind: Panel) =>
  computed({
    get: () => panel.value === kind,
    set: (open) => {
      if (open) panel.value = kind
      else if (panel.value === kind) panel.value = null
    },
  })
const adding = bindPanel('add')
const editing = bindPanel('edit')
const sharing = bindPanel('share')
const suggesting = bindPanel('suggest')
const tagging = bindPanel('tags')
const finding = bindPanel('duplicates')
const showingRecipe = bindPanel('recipe')
const showingNews = bindPanel('news')

const findInPage = (selector: string) => root.value?.querySelector<HTMLElement>(selector)
const findSectionName = (id: string) => findInPage(`[data-section-id="${id}"] [data-section-name-button]`)

const {
  shownId,
  shownRecipe,
  lastShown,
  shownSection,
  shownList,
  shownAt,
  openOn: openRecipePanel,
  isMarked,
  focusAfterClose: focusAfterRecipePanel,
  rememberNeighbour,
} = useRecipePanelOfCookbook({
  root,
  open: showingRecipe,
  layout,
  recipes,
  sectionOf,
  beside,
  findFallback: () => findInPage('[data-add-recipes-open]'),
})

const moveShown = (sectionId: string | null) => shownId.value && moveTo(shownId.value, sectionId)
const stepShown = (delta: Delta) => shownId.value && step(shownId.value, delta)
const coverShown = () => shownId.value && void setCover(shownId.value)

async function takeOutShown() {
  const id = shownId.value
  if (!id) return
  rememberNeighbour(id)
  if (!(await takeOut(id))) return
  await nextTick()
  if (isFocusLost('[data-recipe-panel]')) focusAfterRecipePanel()?.focus()
}

const newSection = ref(false)
const sectionFields = new Map<string, InstanceType<typeof SectionNameField>>()
const newField = ref<InstanceType<typeof SectionNameField> | null>(null)
let madeSection: string | null = null

function keepSectionField(id: string, field: unknown) {
  if (field) sectionFields.set(id, field as InstanceType<typeof SectionNameField>)
  else sectionFields.delete(id)
}

function openNewSection(event: MouseEvent) {
  if (newSection.value) void newField.value?.saveAndStartAnother(event.currentTarget as Element)
  else newSection.value = true
}

async function makeSection(typed: string) {
  madeSection = await addSection(typed)
}

async function closeNewSection(saved: boolean, takeFocus: boolean) {
  newSection.value = false
  if (!takeFocus) return
  await nextTick()
  ;(saved && madeSection ? findSectionName(madeSection) : findInPage('[data-section-new]'))?.focus()
}

async function moveSection(id: string, delta: Delta) {
  if (!stepSection(id, delta)) return
  await nextTick()
  findInPage(`[data-section-menu="${id}"] button`)?.focus()
}

async function dropSectionAndOfferUndo(id: string) {
  if (!(await removeSection(id))) return
  await nextTick()
  if (isFocusLost()) findInPage('[data-cookbook-name]')?.focus()
}

const buildSectionMenu = (section: { id: string }, at: number): MenuItem[] => [
  { label: 'Rename', icon: 'lucide:pencil', data: { 'data-section-rename': '' }, onSelect: () => sectionFields.get(section.id)?.startEditing() },
  { label: 'Move up', icon: 'lucide:arrow-up', disabled: at === 0, data: { 'data-section-up': '' }, onSelect: () => moveSection(section.id, -1) },
  {
    label: 'Move down',
    icon: 'lucide:arrow-down',
    disabled: at === layout.value.sections.length - 1,
    data: { 'data-section-down': '' },
    onSelect: () => moveSection(section.id, 1),
  },
  { label: 'Remove section', icon: 'lucide:trash-2', danger: true, data: { 'data-section-remove': '' }, onSelect: () => dropSectionAndOfferUndo(section.id) },
]

const indexOfSection = (id: string) => layout.value.sections.findIndex((section) => section.id === id)

const openPanel = (kind: Exclude<Panel, 'recipe'>) => (panel.value = kind)

const menu = computed<MenuItem[]>(() => {
  const items: MenuItem[] = [{ label: 'Edit cookbook', icon: 'lucide:pencil', data: { 'data-cookbook-edit': '' }, onSelect: () => openPanel('edit') }]
  if (!wide.value) items.push({ label: 'Share', icon: 'lucide:share-2', data: { 'data-cookbook-share-open': '' }, onSelect: () => openPanel('share') })
  if (modelOffered.value && recipes.value.length >= 1)
    items.push({ label: 'Suggest tags', icon: 'lucide:tags', data: { 'data-tags-suggest': '' }, onSelect: () => openPanel('tags') })
  if (recipes.value.length >= 2)
    items.push({ label: 'Find duplicates', icon: 'lucide:copy', data: { 'data-duplicates-find': '' }, onSelect: () => openPanel('duplicates') })
  if (recipes.value.length > 1 || layout.value.sections.length > 0)
    items.push({ label: 'Change order', icon: 'lucide:arrow-up-down', data: { 'data-cookbook-order': '' }, onSelect: startOrdering })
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
      panel.value = null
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

async function startOrdering() {
  panel.value = null
  newSection.value = false
  ordering.value = true
  await nextTick()
  findInPage('[data-cookbook-name]')?.focus()
}

async function stopOrdering() {
  ordering.value = false
  await nextTick()
  findInPage('button[aria-label="More for this cookbook"]')?.focus()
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
  <div ref="root" data-cookbook>
    <CookbookHeader
      v-if="!ordering"
      :name="name"
      :description="description"
      :recipe-count="recipes.length"
      :colour="listed?.colour"
      :cover="listed?.cover"
      :shared-with="listed?.sharedWith ?? []"
      :household-id="household.householdId"
      :menu="menu"
      :wide="wide"
    >
      <template #tools>
        <AppIconButton full icon="lucide:plus" label="Add recipes" data-add-recipes-open @click="openPanel('add')" />
      </template>
      <template #actions>
        <AppButton label="Add recipes" icon="lucide:plus" data-add-recipes-open @click="openPanel('add')" />
        <AppButton variant="secondary" label="Share" icon="lucide:share-2" data-cookbook-share-open @click="openPanel('share')" />
      </template>
      <CookbookActivityButton v-if="activity.has(cookbook.id)" class="mt-3" :cookbook-id="cookbook.id" @open="showingNews = true" />
    </CookbookHeader>
    <div v-else class="flex items-center justify-between gap-3 px-4 pt-6 md:px-6 lg:px-10">
      <h1 tabindex="-1" class="min-w-0 text-title font-semibold outline-none [overflow-wrap:anywhere]" data-cookbook-name>Order of {{ name }}</h1>
      <AppButton label="Done" data-order-done @click="stopOrdering" />
    </div>

    <div class="flex flex-col gap-3 px-4 pt-4 pb-6 md:px-6 lg:px-10 lg:pt-6.5 lg:pb-12">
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
      <template v-else>
        <CookbookSections :layout="layout" :keep="shownId" :remember="`cookbook ${cookbook.id}`">
          <template #recipe="{ recipe }">
            <li
              :data-recipe-id="recipe.id"
              class="scroll-my-4"
              :class="isMarked(recipe.id) ? 'rounded-2xl bg-accent-soft ring-8 ring-accent-soft' : ''"
              :data-recipe-marked="isMarked(recipe.id) ? '' : undefined"
              data-cookbook-recipe
            >
              <RecipeCard :recipe="recipe" :household-id="household.householdId" :today="today" :people="people" own>
                <template #menu>
                  <AppIconButton icon="lucide:ellipsis" :label="`Move or remove ${recipe.title}`" data-recipe-menu @click="openRecipePanel(recipe.id)" />
                </template>
              </RecipeCard>
            </li>
          </template>
          <template #heading="{ section }">
            <h2 :id="`section-${section.id}`" tabindex="-1" class="flex min-w-0 flex-1 text-[1.375rem] font-bold outline-none sm:text-[1.625rem]" :data-section-id="section.id" data-section-heading>
              <SectionNameField
                :ref="(field) => keepSectionField(section.id, field)"
                :name="section.name"
                :submit="(typed) => renameSection(section.id, typed)"
              />
            </h2>
          </template>
          <template #section-menu="{ section }">
            <span :data-section-menu="section.id">
              <AppMenu :label="`More for ${section.name}`" :items="buildSectionMenu(section, indexOfSection(section.id))" />
            </span>
          </template>
        </CookbookSections>

        <div v-if="newSection" class="mt-5 flex" data-section-new-field>
          <SectionNameField ref="newField" :submit="makeSection" @done="closeNewSection" />
        </div>
        <!-- A press here must not first blur an empty new section away, which would move the button from under it. -->
        <div class="mt-3 flex flex-wrap gap-2" @mousedown="newSection && $event.preventDefault()">
          <AppButton variant="quiet" class="-ml-3 text-primary" label="New section" icon="lucide:list-plus" data-section-new @click="openNewSection" />
          <AppButton
            v-if="modelOffered && layout.loose.length >= 2"
            variant="quiet"
            class="text-primary"
            label="Suggest sections"
            icon="lucide:sparkles"
            data-sections-suggest
            @click="openPanel('suggest')"
          />
        </div>
      </template>
    </div>

    <CookbookFormPanel v-model:open="editing" :cookbook="{ id: cookbook.id, name, description, colour: listed?.colour }" @saved="applySavedDetails" />
    <AddRecipesPanel v-model:open="adding" title="Add recipes" :into="name" :held="ids" :add="add" :take-out="takeOut" :offline="needsConnection" />
    <CookbookRecipePanel
      v-model:open="showingRecipe"
      :recipe="shownRecipe ?? lastShown"
      :cookbook-name="name"
      :sections="layout.sections"
      :section-id="shownSection?.id ?? null"
      :first="shownAt <= 0"
      :last="shownAt === shownList.length - 1"
      coverable
      :is-cover="!!listed?.cover && listed.cover.recipeId === shownId"
      :focus-after-close="focusAfterRecipePanel"
      @move="moveShown"
      @step="stepShown"
      @cover="coverShown"
      @remove="takeOutShown"
    />
    <CookbookActivityPanel
      v-model:open="showingNews"
      :cookbook-id="cookbook.id"
      :recipe-to="(id) => `/recipes/${id}`"
      :find-button="() => findInPage('[data-activity-open]')"
    />
    <CookbookSharePanel v-model:open="sharing" :cookbook-id="cookbook.id" :cookbook-name="name" />
    <SuggestSectionsSheet v-model:open="suggesting" :suggest="suggestSections" :accept="acceptSections" :focus-after="(id) => findInPage(`[data-section-id='${id}']`)" />
    <SuggestTagsSheet v-model:open="tagging" :suggest="suggestTags" :accept="acceptTags" />
    <FindDuplicatesSheet v-model:open="finding" :find="findDuplicates" :remove="remove" :set-different="setDifferent" />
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
