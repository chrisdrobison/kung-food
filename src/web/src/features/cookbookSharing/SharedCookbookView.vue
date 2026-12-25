<script setup lang="ts">
import { computed, nextTick, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import CookbookActivityButton from '@/features/cookbookActivity/CookbookActivityButton.vue'
import CookbookActivityPanel from '@/features/cookbookActivity/CookbookActivityPanel.vue'
import CookbookHeader from '@/features/cookbook/CookbookHeader.vue'
import CookbookOrderList from '@/features/cookbook/CookbookOrderList.vue'
import CookbookRecipePanel from '@/features/cookbook/CookbookRecipePanel.vue'
import CookbookSections from '@/features/cookbook/CookbookSections.vue'
import { formatRecipeCount, getFailureMessage } from '@/features/cookbook/cookbookSource'
import { useCookbookRecipes } from '@/features/cookbook/useCookbookRecipes'
import { isFocusLost, useRecipePanelOfCookbook } from '@/features/cookbook/useRecipePanelOfCookbook'
import { getTodayDate } from '@/features/planning/weekDates'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import type { Delta } from '@/features/recipe/editor/moves'
import RecipeCard from '@/features/recipe/RecipeCard.vue'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import type { MenuItem } from '@/ui/AppMenu.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'
import { type SharedCookbookContents, leaveShared, loadSharedCookbook, saveSharedOrder, takeOutOfShared } from './cookbookSharingSource'
import SaveCopyButton from './SaveCopyButton.vue'
import SaveCopySwap from './SaveCopySwap.vue'
import SharedRecipeLine from './SharedRecipeLine.vue'
import { formatRemoveRecipeQuestion, formatRemoveRecipeWarning, saveCopyLabel } from './sharingText'
import { useSavingCopies } from './useSavingCopies'

const props = defineProps<{ cookbook: SharedCookbookContents }>()

const router = useRouter()
const household = useHouseholdStore()
const today = getTodayDate()
const wide = useMediaQuery('(min-width: 64rem)')
const beside = useMediaQuery('(min-width: 80rem)')

const editor = computed(() => props.cookbook.role === 'Editor')

const cover = ref(props.cookbook.cover)
let coverAsked = 0
let coverTaken = 0

/** Reads the shared cookbook again and takes its cover, which the server decides; an older answer never replaces a newer one. */
async function reloadCookbook() {
  const mine = ++coverAsked
  const read = await loadSharedCookbook(props.cookbook.id)
  if (mine > coverTaken) {
    coverTaken = mine
    cover.value = read.cover
  }
  return read
}

/** Sends a change and then reads the cover it leaves, without holding the change up or failing it. */
async function changeAndReadCover(change: Promise<void>) {
  await change
  void reloadCookbook().catch(() => undefined)
}

const {
  layout,
  recipes,
  saveState,
  problem: changeProblem,
  announcement,
  drop,
  step,
  dropSection,
  stepSection,
  moveTo,
  sectionOf,
  remove: takeRecipeOut,
} = useCookbookRecipes(
  props.cookbook.id,
  () => props.cookbook.name,
  props.cookbook,
  {
    reload: reloadCookbook,
    saveOrder: (order) => changeAndReadCover(saveSharedOrder(props.cookbook.id, order)),
    remove: (recipeId) => changeAndReadCover(takeOutOfShared(props.cookbook.id, recipeId)),
    add: () => Promise.reject(new Error('A shared cookbook takes no new recipes.')),
  },
)
useErrorToast(changeProblem)
const { findCopy, isSaving, save } = useSavingCopies(props.cookbook.id, () => recipes.value)

const root = ref<HTMLElement | null>(null)
const findInPage = (selector: string) => root.value?.querySelector<HTMLElement>(selector)
const ordering = ref(false)
const showingRecipe = ref(false)
const showingNews = ref(false)
// One side panel at a time.
watch(showingRecipe, (open) => open && (showingNews.value = false))
watch(showingNews, (open) => open && (showingRecipe.value = false))
const closePanels = () => {
  showingRecipe.value = false
  showingNews.value = false
}
const {
  shownId,
  shownRecipe,
  lastShown,
  shownSection,
  shownList,
  shownAt,
  openOn,
  isMarked,
  focusAfterClose,
  findRecipeButton,
  rememberNeighbour,
} = useRecipePanelOfCookbook({
  root,
  open: showingRecipe,
  layout,
  recipes,
  sectionOf,
  beside,
  findFallback: () => findInPage('[data-cookbook-name]'),
})

/** The recipe the question is about; the question is open while there is one. */
const taking = ref<{ id: string; title: string } | null>(null)
/** The recipes being taken out; the question is busy only about one of these. */
const takingOut = reactive(new Set<string>())
const takingShown = computed(() => !!taking.value && takingOut.has(taking.value.id))
let asked: { id: string; next: string | null } | null = null
let taken = false
const removing = ref(false)
const working = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem)

// The question takes the focus as the panel closes, so the panel must not send it to the card.
const focusAfterPanel = () => (taking.value ? { focus: () => {} } : focusAfterClose())

function askToTakeOut() {
  const recipe = shownRecipe.value
  if (!recipe) return
  asked = { id: recipe.id, next: rememberNeighbour(recipe.id) }
  taken = false
  taking.value = recipe
  showingRecipe.value = false
}

function focusAfterQuestion() {
  if (!asked) return null
  // A take-out that is refused because the recipe has already gone leaves no card either.
  return (taken ? null : findRecipeButton(asked.id)) ?? (asked.next ? findRecipeButton(asked.next) : null) ?? findInPage('[data-cookbook-name]')
}

async function takeOut() {
  const sent = taking.value
  if (!sent || takingOut.has(sent.id)) return
  takingOut.add(sent.id)
  const gone = await takeRecipeOut(sent.id)
  takingOut.delete(sent.id)
  if (asked?.id === sent.id) taken = gone
  // A question about another recipe stays as it is.
  if (taking.value && taking.value.id !== sent.id) return
  taking.value = null
  await nextTick()
  if (isFocusLost()) focusAfterQuestion()?.focus()
}

const moveShown = (sectionId: string | null) => shownId.value && moveTo(shownId.value, sectionId)
const stepShown = (delta: Delta) => shownId.value && step(shownId.value, delta)
const saveShown = async () => shownRecipe.value && save(shownRecipe.value)

const menu = computed<MenuItem[]>(() => {
  const items: MenuItem[] = []
  if (editor.value && (recipes.value.length > 1 || layout.value.sections.length > 0))
    items.push({ label: 'Change order', icon: 'lucide:arrow-up-down', data: { 'data-cookbook-order': '' }, onSelect: startOrdering })
  items.push({
    label: 'Remove',
    icon: 'lucide:trash-2',
    danger: true,
    data: { 'data-shared-cookbook-remove': '' },
    onSelect: () => {
      closePanels()
      problem.value = null
      removing.value = true
    },
  })
  return items
})

async function startOrdering() {
  closePanels()
  ordering.value = true
  await nextTick()
  findInPage('[data-cookbook-name]')?.focus()
}

async function stopOrdering() {
  ordering.value = false
  await nextTick()
  findInPage('button[aria-label="More for this cookbook"]')?.focus()
}

async function remove() {
  working.value = true
  problem.value = null
  try {
    await leaveShared(props.cookbook.id)
    removing.value = false
    await router.replace('/cookbooks')
  } catch (error) {
    problem.value = getFailureMessage(toFailure(error))
  } finally {
    working.value = false
  }
}

const findRecipeAddress = (id: string) => `/cookbooks/shared/${props.cookbook.id}/recipes/${id}`
</script>

<template>
  <div ref="root" data-shared-cookbook-page>
    <CookbookHeader
      v-if="!ordering"
      :name="cookbook.name"
      :description="cookbook.description"
      :recipe-count="recipes.length"
      :colour="cookbook.colour"
      :cover="cover"
      :shared-with="[]"
      :household-id="household.householdId"
      :cookbook-id="cookbook.id"
      :menu="menu"
      :wide="wide"
    >
      <template #line>
        <p class="mt-1.5 text-base font-semibold [overflow-wrap:anywhere] lg:mt-2" data-shared-line>
          <span data-shared-from>From {{ cookbook.householdName }}</span
          ><span class="font-normal text-ink-muted"> · <span data-cookbook-count>{{ formatRecipeCount(recipes.length) }}</span><template v-if="editor"> · You can change it</template></span>
        </p>
      </template>
      <template #actions>
        <CookbookActivityButton :cookbook-id="cookbook.id" @open="showingNews = true" />
      </template>
      <template #below>
        <CookbookActivityButton class="mt-3" :cookbook-id="cookbook.id" @open="showingNews = true" />
      </template>
    </CookbookHeader>
    <div v-else class="flex items-center justify-between gap-3 px-4 pt-6 md:px-6 lg:px-10">
      <h1 tabindex="-1" class="min-w-0 text-title font-semibold outline-none [overflow-wrap:anywhere]" data-cookbook-name>Order of {{ cookbook.name }}</h1>
      <AppButton label="Done" data-order-done @click="stopOrdering" />
    </div>

    <div class="flex flex-col gap-3 px-4 pt-4 pb-6 md:px-6 lg:px-10 lg:pt-6.5 lg:pb-12">
      <p v-if="editor" role="status" class="text-sm text-ink-muted empty:sr-only" data-cookbook-saved>{{ saveState === 'saving' ? 'Saving…' : saveState === 'saved' ? 'Saved' : '' }}</p>
      <p class="sr-only" role="status" aria-live="polite" data-cookbook-announcement>{{ announcement }}</p>

      <CookbookOrderList
        v-if="ordering"
        :layout="layout"
        :step="step"
        :step-section="stepSection"
        :cookbook-id="cookbook.id"
        @drop="drop"
        @drop-section="dropSection"
      />
      <CookbookSections v-else :layout="layout" hide-empty :keep="shownId" :remember="`cookbook ${cookbook.id}`">
        <template #recipe="{ recipe }">
          <li
            :data-recipe-id="recipe.id"
            class="scroll-my-4"
            :class="isMarked(recipe.id) ? 'rounded-2xl bg-accent-soft ring-8 ring-accent-soft' : ''"
            :data-recipe-marked="isMarked(recipe.id) ? '' : undefined"
            data-shared-recipe
          >
            <RecipeCard :recipe="recipe" :household-id="household.householdId" :today="today" :cookbook-id="cookbook.id" :to="findRecipeAddress(recipe.id)" whole-title>
              <template #line><SharedRecipeLine :recipe="recipe" /></template>
              <template #menu>
                <AppIconButton v-if="editor" icon="lucide:ellipsis" :label="`More for ${recipe.title}`" data-recipe-menu @click="openOn(recipe.id)" />
                <SaveCopyButton v-else :title="recipe.title" :copy-id="findCopy(recipe.id)" :saving="isSaving(recipe.id)" :save="() => save(recipe)" />
              </template>
            </RecipeCard>
          </li>
        </template>
      </CookbookSections>
    </div>

    <CookbookActivityPanel
      v-model:open="showingNews"
      :cookbook-id="cookbook.id"
      :recipe-to="findRecipeAddress"
      :find-button="() => findInPage('[data-activity-open]')"
      shared
    />
    <CookbookRecipePanel
      v-if="editor"
      v-model:open="showingRecipe"
      :recipe="shownRecipe ?? lastShown"
      :cookbook-name="cookbook.name"
      :sections="layout.sections"
      :section-id="shownSection?.id ?? null"
      :first="shownAt <= 0"
      :last="shownAt === shownList.length - 1"
      remove-words="Take it out of the cookbook"
      :focus-after-close="focusAfterPanel"
      @move="moveShown"
      @step="stepShown"
      @remove="askToTakeOut"
    >
      <div v-if="shownId" class="flex flex-col items-start">
        <AppButton
          variant="quiet"
          class="-ml-3 text-primary"
          label="Edit the recipe"
          icon="lucide:pencil"
          :to="{ name: 'shared-recipe-edit', params: { cookbookId: cookbook.id, recipeId: shownId } }"
          data-shared-recipe-edit
        />
        <SaveCopySwap :key="shownId" :copy-id="findCopy(shownId)" :saving="isSaving(shownId)" :save="saveShown">
          <template #default="{ press }">
            <AppButton v-if="findCopy(shownId)" variant="quiet" class="-ml-3 text-primary" label="Open your copy" icon="lucide:check" :to="`/recipes/${findCopy(shownId)}`" data-shared-recipe-copied />
            <AppButton v-else variant="quiet" class="-ml-3 text-primary" :label="saveCopyLabel" icon="lucide:plus" :loading="isSaving(shownId)" data-shared-recipe-copy @click="press" />
          </template>
        </SaveCopySwap>
      </div>
    </CookbookRecipePanel>

    <AppDialog
      :open="taking !== null"
      :title="taking ? formatRemoveRecipeQuestion(taking.title) : ''"
      :focus-after-close="focusAfterQuestion"
      @update:open="!$event && (taking = null)"
    >
      <p class="break-words" data-take-out-warning>{{ formatRemoveRecipeWarning(cookbook.householdName) }}</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="takingShown" @click="taking = null" />
        <AppButton variant="danger" label="Take it out" :loading="takingShown" data-take-out-confirm @click="takeOut" />
      </template>
    </AppDialog>

    <AppDialog v-model:open="removing" title="Remove this cookbook?">
      <div class="space-y-3">
        <p data-shared-remove-warning>You will need a new link to read it again.</p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="removing = false" />
        <AppButton variant="danger" label="Remove" :loading="working" data-shared-cookbook-remove-confirm @click="remove" />
      </template>
    </AppDialog>
  </div>
</template>
