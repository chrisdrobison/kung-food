<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import CookbookActivityButton from '@/features/cookbookActivity/CookbookActivityButton.vue'
import CookbookOrderList from '@/features/cookbook/CookbookOrderList.vue'
import CookbookSections from '@/features/cookbook/CookbookSections.vue'
import MoveToSectionDialog from '@/features/cookbook/MoveToSectionDialog.vue'
import { failureMessage } from '@/features/cookbook/cookbookSource'
import { useCookbookRecipes } from '@/features/cookbook/useCookbookRecipes'
import { todayLocal } from '@/features/cookLog/cookLog'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import RecipeCard from '@/features/recipe/RecipeCard.vue'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import type { RecipeListItem } from '@/api'
import { type SharedCookbookContents, leaveShared, loadSharedCookbook, saveSharedOrder, takeOutOfShared } from './cookbookSharingSource'
import { removeRecipeQuestion, removeRecipeWarning } from './sharingWords'

const props = defineProps<{ cookbook: SharedCookbookContents }>()

const router = useRouter()
const household = useHouseholdStore()
const today = todayLocal()

const editor = computed(() => props.cookbook.role === 'Editor')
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
    reload: () => loadSharedCookbook(props.cookbook.id),
    saveOrder: (order) => saveSharedOrder(props.cookbook.id, order),
    remove: (recipeId) => takeOutOfShared(props.cookbook.id, recipeId),
    add: () => Promise.reject(new Error('A shared cookbook takes no new recipes.')),
  },
)

const root = ref<HTMLElement | null>(null)
const heading = ref<HTMLElement | null>(null)
const ordering = ref(false)
const taking = ref<RecipeListItem | null>(null)
const moving = ref<RecipeListItem | null>(null)
const takingOut = ref(false)
// The card whose menu opened the question is gone once the recipe is taken out.
const afterTaking = ref<string | null>(null)
const removing = ref(false)
const working = ref(false)
const problem = ref<string | null>(null)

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
      problem.value = null
      removing.value = true
    },
  })
  return items
})

const recipeMenu = (recipe: RecipeListItem): MenuItem[] => [
  ...(layout.value.sections.length > 0
    ? [{ label: 'Move to section', icon: 'lucide:arrow-right-left' as const, data: { 'data-recipe-move': '' }, onSelect: () => (moving.value = recipe) }]
    : []),
  { label: 'Remove from cookbook', icon: 'lucide:x', data: { 'data-recipe-take-out': '' }, onSelect: () => (taking.value = recipe) },
]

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

async function takeOut() {
  const recipe = taking.value
  if (!recipe) return
  const at = recipes.value.findIndex((r) => r.id === recipe.id)
  const next = recipes.value[at + 1] ?? recipes.value[at - 1]
  takingOut.value = true
  afterTaking.value = null
  const taken = await takeRecipeOut(recipe.id)
  takingOut.value = false
  if (taken) afterTaking.value = next ? `[data-recipe-id="${next.id}"] [data-recipe-menu]` : '[data-cookbook-name]'
  taking.value = null
}

async function remove() {
  working.value = true
  problem.value = null
  try {
    await leaveShared(props.cookbook.id)
    removing.value = false
    await router.replace('/cookbooks')
  } catch (error) {
    problem.value = failureMessage(failureOf(error))
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div ref="root" class="p-4 md:p-6" data-shared-cookbook-page>
    <template v-if="!ordering">
      <RouterLink to="/cookbooks" class="inline-flex min-h-(--kf-target) items-center gap-1 text-sm text-ink-muted underline">
        <AppIcon name="lucide:chevron-left" class="size-4" aria-hidden="true" />Cookbooks
      </RouterLink>
      <div class="flex items-center justify-between gap-3">
        <h1 ref="heading" tabindex="-1" class="min-w-0 text-2xl font-semibold break-words outline-none" data-cookbook-name>
          {{ cookbook.name }} <span class="ml-1 text-lg font-normal text-ink-muted" data-cookbook-count>{{ recipes.length }}</span>
        </h1>
        <AppMenu label="More for this cookbook" :items="menu" />
      </div>
      <p class="text-ink-muted break-words" data-shared-from>From {{ cookbook.householdName }}</p>
      <p v-if="cookbook.description" class="mt-1 break-words whitespace-pre-line text-ink-muted" data-cookbook-description>{{ cookbook.description }}</p>
      <CookbookActivityButton class="mt-2" :cookbook-id="cookbook.id" :recipe-to="(id) => `/cookbooks/shared/${cookbook.id}/recipes/${id}`" />
    </template>
    <div v-else class="flex items-center justify-between gap-3">
      <h1 ref="heading" tabindex="-1" class="min-w-0 text-2xl font-semibold break-words outline-none" data-cookbook-name>Order of {{ cookbook.name }}</h1>
      <AppButton label="Done" data-order-done @click="stopOrdering" />
    </div>

    <div class="mt-4 flex flex-col gap-3">
      <p v-if="editor" role="status" class="text-sm text-ink-muted empty:sr-only" data-cookbook-saved>{{ saveState === 'saving' ? 'Saving…' : saveState === 'saved' ? 'Saved' : '' }}</p>
      <AppAlert v-if="changeProblem" class="sm:max-w-xl" data-cookbook-problem>{{ changeProblem }}</AppAlert>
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
      <CookbookSections v-else :layout="layout" hide-empty>
        <template #recipe="{ recipe }">
          <li :data-recipe-id="recipe.id" data-shared-recipe>
            <RecipeCard
              :recipe="recipe"
              :household-id="household.householdId"
              :today="today"
              :cookbook-id="cookbook.id"
              :to="`/cookbooks/shared/${cookbook.id}/recipes/${recipe.id}`"
            >
              <template v-if="editor" #menu>
                <AppMenu :label="`More for ${recipe.title}`" :items="recipeMenu(recipe)">
                  <template #trigger><AppIconButton icon="lucide:ellipsis" :label="`More for ${recipe.title}`" data-recipe-menu /></template>
                </AppMenu>
              </template>
            </RecipeCard>
          </li>
        </template>
      </CookbookSections>
    </div>

    <MoveToSectionDialog
      :recipe="moving"
      :sections="layout.sections"
      :current="moving ? (sectionOf(moving.id)?.id ?? null) : null"
      :focus-after="(id) => root?.querySelector<HTMLElement>(`[data-recipe-id='${id}'] [data-recipe-menu]`)"
      @move="moveTo"
      @close="moving = null"
    />

    <AppDialog
      :open="taking !== null"
      :title="taking ? removeRecipeQuestion(taking.title) : ''"
      :focus-after-close="() => (afterTaking ? root?.querySelector<HTMLElement>(afterTaking) : null)"
      @update:open="!$event && (taking = null)"
    >
      <p data-take-out-warning>{{ removeRecipeWarning(cookbook.householdName) }}</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="takingOut" @click="taking = null" />
        <AppButton variant="danger" label="Remove" :loading="takingOut" data-take-out-confirm @click="takeOut" />
      </template>
    </AppDialog>

    <AppDialog v-model:open="removing" title="Remove this cookbook?">
      <div class="space-y-3">
        <p data-shared-remove-warning>You will need a new link to read it again.</p>
        <AppAlert v-if="problem">{{ problem }}</AppAlert>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="removing = false" />
        <AppButton variant="danger" label="Remove" :loading="working" data-shared-cookbook-remove-confirm @click="remove" />
      </template>
    </AppDialog>
  </div>
</template>
