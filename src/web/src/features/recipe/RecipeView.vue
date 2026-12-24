<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { useOnline } from '@/features/export/useOnline'
import { useRecipeFit } from '@/features/pantry/useRecipeFit'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import PlanThisButton from '../planning/PlanThisButton.vue'
import RecipePlannedLine from '../planning/RecipePlannedLine.vue'
import AddToShoppingButton from '../shopping/AddToShoppingButton.vue'
import CookbookLinks from '../cookbook/CookbookLinks.vue'
import RecipeCookbooks from '../cookbook/RecipeCookbooks.vue'
import { useRecipeCookbooks } from '../cookbook/useRecipeCookbooks'
import CookHistoryPanel from '../cookLog/CookHistoryPanel.vue'
import { useCookLog } from '../cookLog/useCookLog'
import RecipeConversations from '../recipeComments/RecipeConversations.vue'
import { buildCookSteps, nameStepTimer } from './cook/cookSteps'
import { formatSpokenDuration } from './cook/cookTimers'
import CookTimerTray from './cook/CookTimerTray.vue'
import type { StepTime } from './cook/stepTimes'
import { useCookTimers } from './cook/useCookTimers'
import DeleteRecipe from './delete/DeleteRecipe.vue'
import { buildRecipeExportAddress } from '../export/exportAddress'
import RecipePicture from './photo/RecipePicture.vue'
import RecipeFactsRow from './RecipeFactsRow.vue'
import RecipeFoodConflicts from './RecipeFoodConflicts.vue'
import RecipeTags from './RecipeTags.vue'
import RecipeCopiedFromLine from './RecipeCopiedFromLine.vue'
import RecipeSourceLine from './RecipeSourceLine.vue'
import RecipePanels from './RecipePanels.vue'
import RecipeVerdictLine from './RecipeVerdictLine.vue'
import { buildRecipePrintAddress } from './printAddress'
import { isScale, parseScale, type Recipe } from './recipeModel'
import { useRecipeViewSettings } from './useRecipeViewSettings'
import { useWakeLock } from './useWakeLock'

const props = defineProps<{ recipe: Recipe; offline?: boolean }>()
defineEmits<{ corrected: [] }>()

const { scale, units, weightUnit } = useRecipeViewSettings(props.recipe.id)

const route = useRoute()
const router = useRouter()
if (route.query.scale !== undefined) {
  if (isScale(route.query.scale)) scale.value = route.query.scale
  void router.replace({ query: { ...route.query, scale: undefined } })
}

useWakeLock()
const { summary } = useCookLog(props.recipe.id, props.recipe.cookLog ?? null)

const plannedAgain = ref(0)

const factor = computed(() => parseScale(scale.value))

const household = useHouseholdStore()
const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const offlineNeeds = 'recipe-offline-needs'
const desktop = useMediaQuery('(min-width: 64rem)')
const roomy = useMediaQuery('(min-width: 40rem)')

const fit = useRecipeFit(props.recipe.id, blocked)

const deleting = ref<InstanceType<typeof DeleteRecipe> | null>(null)
const history = ref<InstanceType<typeof CookHistoryPanel> | null>(null)
const shopping = ref<InstanceType<typeof AddToShoppingButton> | null>(null)
const panels = ref<InstanceType<typeof RecipePanels> | null>(null)
const cookbooks = useRecipeCookbooks(props.recipe.id, props.recipe.title, !!props.offline)
const linkedCookbooks = computed(() => (props.offline ? [] : cookbooks.holding))

const steps = buildCookSteps(props.recipe)
const ingredientIds = computed(() => new Set(props.recipe.groups.flatMap((group) => group.ingredients.map((ingredient) => ingredient.id))))
const nameStep = (step: number) => nameStepTimer(steps, (id) => ingredientIds.value.has(id), step)
const cookTimers = useCookTimers(props.recipe.id, props.recipe.edits, nameStep)
const announcement = ref('')
const tray = ref<HTMLElement | null>(null)

/** The list of timers' height, so what sticks to the window can stay clear of it. */
const trayHeight = ref(0)
const trayObserver = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(([entry]) => (trayHeight.value = entry?.borderBoxSize?.[0]?.blockSize ?? 0))
watch(tray, (element) => {
  trayObserver?.disconnect()
  trayHeight.value = 0
  if (element) trayObserver?.observe(element)
})
onBeforeUnmount(() => trayObserver?.disconnect())

function focusTimer(id: string) {
  const row = tray.value?.querySelector<HTMLElement>(`[data-timer-id="${id}"]`)
  row?.focus()
  row?.scrollIntoView?.({ block: 'nearest' })
}

function startTimer(step: number, time: StepTime) {
  const { id, started } = cookTimers.start(step, time)
  if (!started) return focusTimer(id)
  announcement.value = `${nameStep(step)} timer started for ${formatSpokenDuration(time.seconds)}`
}

async function removeTimer(id: string) {
  const step = cookTimers.find(id)?.step
  cookTimers.remove(id)
  await nextTick()
  if (step) await panels.value?.showStep(step, true)
}

// The list the member came from, with its filters, when they came from it.
const cameFrom: unknown = window.history.state?.back
const listAddress = typeof cameFrom === 'string' && /^\/recipes(\?|$)/.test(cameFrom) ? cameFrom : '/recipes'

const menu = computed<MenuItem[]>(() => {
  const address = household.householdId ? buildRecipeExportAddress(household.householdId, props.recipe.id) : null
  const items: MenuItem[] = [{ label: 'I cooked this', icon: 'lucide:check', disabled: blocked.value, data: { 'data-cooked-this': '' }, onSelect: () => history.value?.showForm() }]
  if (!roomy.value) items.push({ label: 'Add to shopping', icon: 'lucide:shopping-cart', disabled: blocked.value, data: { 'data-add-to-shopping': '' }, onSelect: () => shopping.value?.show() })
  items.push({ label: 'Edit', icon: 'lucide:pencil', to: `/recipes/${props.recipe.id}/edit`, data: { 'data-recipe-edit': '' } })
  if (!props.offline && cookbooks.loaded) items.push({ label: 'Cookbooks', icon: 'lucide:book-open', data: { 'data-recipe-cookbooks-open': '' }, onSelect: () => (cookbooks.open = true) })
  items.push({ label: 'Versions', icon: 'lucide:history', to: `/recipes/${props.recipe.id}/history`, data: { 'data-recipe-history': '' } })
  if (address)
    items.push({
      label: 'Download',
      icon: 'lucide:download',
      to: blocked.value ? undefined : address,
      external: true,
      download: true,
      disabled: blocked.value,
      data: { 'data-download-recipe': '' },
    })
  const householdId = household.householdId
  if (householdId)
    items.push({
      label: 'Print',
      icon: 'lucide:printer',
      disabled: blocked.value,
      data: { 'data-recipe-print': '' },
      onSelect: () => window.open(buildRecipePrintAddress(householdId, props.recipe.id, scale.value, units.value, weightUnit.value), '_blank'),
    })
  items.push({ label: 'Delete', icon: 'lucide:trash-2', danger: true, disabled: blocked.value, data: { 'data-recipe-delete': '' }, onSelect: () => deleting.value?.ask() })
  return items
})

const titleSize = computed(() => (props.recipe.title.length > 40 ? 'text-[1.75rem] lg:text-[2.25rem] xl:text-[2.75rem]' : 'text-[2.125rem] lg:text-[2.75rem] xl:text-[3.75rem]'))
</script>

<template>
  <div :style="{ '--kf-tray-room': `${trayHeight}px` }">
    <header class="lg:grid lg:grid-cols-2" data-recipe-header>
      <div class="relative h-47.5 sm:h-72 lg:order-2 lg:h-auto lg:min-h-100">
        <RecipePicture class="absolute inset-0" :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" />
        <RouterLink v-if="!desktop" :to="listAddress" aria-label="Back to recipes" class="absolute top-3.5 left-3 flex size-11 items-center justify-center rounded-full bg-white text-sage-900 shadow-md" data-back-to-recipes>
          <AppIcon name="lucide:chevron-left" class="size-6" aria-hidden="true" />
        </RouterLink>
      </div>
      <div class="flex min-w-0 flex-col justify-center px-4 pt-3 md:px-6 lg:order-1 lg:bg-tint lg:px-4 lg:py-8.5 xl:pr-8 xl:pl-10" data-recipe-words>
        <div v-if="desktop" class="mb-5 min-h-[max(1.375rem,var(--kf-hit))]">
          <CookbookLinks :cookbooks="linkedCookbooks" />
        </div>
        <h1 class="break-words lg:leading-[1.02]!" :class="titleSize">{{ recipe.title }}</h1>
        <RecipeFactsRow class="mt-1.5 sm:mt-4" :recipe="recipe" :factor="factor" />
        <RecipeVerdictLine class="mt-1 self-start max-sm:self-stretch sm:mt-4" :recipe-id="recipe.id" @open="history?.showHistory()" />
        <RecipeFoodConflicts class="mt-3 -mb-4" :conflicts="recipe.foodConflicts" />
        <div class="mt-1.5 flex flex-wrap items-center gap-2.5 [--kf-control:3.25rem] [--kf-px:1.125rem] sm:mt-5 lg:gap-1.5 lg:[--kf-control:3.125rem] lg:[--kf-px:0.5rem] xl:gap-2.5 xl:[--kf-px:1.125rem]" data-recipe-actions>
          <AppButton v-if="steps.length > 0" variant="cook" class="max-sm:flex-1" label="Start cooking" icon="lucide:flame" :to="`/recipes/${recipe.id}/cook`" />
          <PlanThisButton label="Plan" icon="lucide:calendar-days" :recipe-id="recipe.id" :title="recipe.title" :scale="scale" :offline="offline" :describedby="offlineNeeds" @planned="plannedAgain += 1" />
          <AddToShoppingButton ref="shopping" label="Shop" icon="lucide:shopping-cart" :bare="!roomy" :recipe="recipe" :scale="scale" :units="units" :weight-unit="weightUnit" :offline="offline" :describedby="offlineNeeds" :fit="fit" />
          <span class="inline-flex">
            <AppMenu label="More for this recipe" :items="menu">
              <template #trigger><AppIconButton full icon="lucide:ellipsis" label="More for this recipe" /></template>
            </AppMenu>
          </span>
        </div>
        <p v-if="blocked" :id="offlineNeeds" class="mt-2 text-sm text-ink-muted" data-offline-needs>These need a connection: plan, shopping, cooked, download, print and delete.</p>
        <RecipePlannedLine :recipe-id="recipe.id" :offline="offline" :refresh="plannedAgain" />
      </div>
    </header>
    <div class="mx-4 mt-3 border-t border-line pt-2.5 md:mx-6 lg:mx-4 lg:mt-0 lg:border-0 lg:pt-9 xl:mx-10">
      <RecipePanels ref="panels" v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" :recipe="recipe" :fit="fit" :correct-weights="!blocked" :cook-log="summary" :timers="cookTimers" @time="startTimer" @corrected="$emit('corrected')" />
    </div>
    <div class="px-4 pb-4 md:px-6 md:pb-6 lg:px-4 xl:px-10">
      <div class="mt-8 space-y-3 empty:hidden" data-recipe-foot>
        <RecipeSourceLine :source="recipe.source" />
        <RecipeCopiedFromLine :copied-from="recipe.copiedFrom" />
        <CookbookLinks v-if="!desktop" :cookbooks="linkedCookbooks" />
        <RecipeTags :tags="recipe.tags" />
      </div>
      <RecipeConversations :recipe-id="recipe.id" :offline="offline" />
    </div>
    <p class="sr-only" role="status" aria-live="polite" data-cook-announcement>{{ announcement }}</p>
    <p class="sr-only" aria-live="assertive" aria-atomic="true" data-timer-announcement>{{ cookTimers.announcement.value }}</p>
    <div v-if="cookTimers.rows.value.length > 0" ref="tray" class="sticky bottom-[calc(5rem+env(safe-area-inset-bottom))] z-[5] bg-ground pb-1 lg:bottom-0">
      <CookTimerTray
        :rows="cookTimers.rows.value"
        :sound-on="cookTimers.soundOn.value"
        @pause="cookTimers.pauseTimer"
        @resume="cookTimers.resume"
        @add-minute="cookTimers.addMinute"
        @remove="removeTimer"
        @go-to="panels?.showStep($event)"
        @toggle-sound="cookTimers.toggleSound"
      />
    </div>
    <RecipeCookbooks :model-value="cookbooks" />
    <CookHistoryPanel ref="history" :recipe-id="recipe.id" :recipe-title="recipe.title" :recipe-yield="recipe.yield" :scale="scale" :offline="offline" />
    <DeleteRecipe
      ref="deleting"
      :recipe-id="recipe.id"
      :title="recipe.title"
      :edits="recipe.edits"
      :kept="recipe.imported ? (recipe.imported.file ? 'file' : recipe.imported.pasted ? 'text' : 'page') : undefined"
    />
  </div>
</template>
