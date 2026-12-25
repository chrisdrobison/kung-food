<script setup lang="ts">
import { computed, ref, useTemplateRef, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { useOnline } from '@/features/export/useOnline'
import MenuBand from '@/features/menus/MenuBand.vue'
import MenuBars from '@/features/menus/MenuBars.vue'
import MenuDishPanel from '@/features/menus/MenuDishPanel.vue'
import MenuFormPanel from '@/features/menus/MenuFormPanel.vue'
import MenuSchedule from '@/features/menus/MenuSchedule.vue'
import { describeMenuFacts, formatMenuWhen, needsConnection } from '@/features/menus/menus'
import { findNextStep, formatStampTime } from '@/features/menus/menuTimes'
import { useMenu } from '@/features/menus/useMenu'
import { useNowStamp } from '@/features/menus/useNowStamp'
import { getTodayDate } from '@/features/planning/weekDates'
import AddRecipesPanel from '@/features/recipe/AddRecipesPanel.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'

const route = useRoute()
const router = useRouter()
const online = useOnline()
const wide = useMediaQuery('(min-width: 64rem)')
const today = getTodayDate()
const now = useNowStamp()
const { menu, status, problem, missing, deleting, load, edit, remove, addDish, setScale, takeOff } = useMenu(String(route.params.menuId))

type Panel = { kind: 'add' | 'edit' } | { kind: 'dish'; id: string }
/** The one side panel that is open. */
const panel = ref<Panel | null>(null)
const bindPanel = (kind: Panel['kind']) =>
  computed({
    get: () => panel.value?.kind === kind,
    set: (open) => {
      if (!open && panel.value?.kind === kind) panel.value = null
    },
  })
const adding = bindPanel('add')
const editing = bindPanel('edit')
const changing = bindPanel('dish')
const confirming = ref(false)

function openPanel(next: Panel) {
  panel.value = next
}

const dishId = computed(() => (panel.value?.kind === 'dish' ? panel.value.id : null))
const dish = computed(() => menu.value?.dishes.find((each) => each.id === dishId.value) ?? null)
watch(dish, (now) => !now && changing.value && (panel.value = null))
const startsAt = computed(() => {
  const first = menu.value?.timeline.find((entry) => entry.dishId === dishId.value && entry.dishId)
  return first && menu.value ? formatStampTime(first.at, menu.value.date) : null
})

const facts = computed(() => {
  if (!menu.value) return null
  const first = menu.value.timeline.find((entry) => entry.kind !== 'Serve')
  return describeMenuFacts(menu.value.people, first?.at, menu.value.date)
})
const nextStep = computed(() => (menu.value ? findNextStep(menu.value.timeline, now.value) : null))

const held = computed(() => new Set((menu.value?.dishes ?? []).map((each) => each.recipeId)))
const takeOutRecipe = (recipeId: string) => takeOff(menu.value!.dishes.find((each) => each.recipeId === recipeId)!.id)

const menuItems = computed<MenuItem[]>(() => [
  { label: 'Edit', icon: 'lucide:pencil', disabled: !online.value, data: { 'data-menu-edit': '' } as Record<string, string>, onSelect: () => openPanel({ kind: 'edit' }) },
  { label: 'Delete', icon: 'lucide:trash-2', danger: true, disabled: !online.value, data: { 'data-menu-delete': '' } as Record<string, string>, onSelect: () => (confirming.value = true) },
])

const page = useTemplateRef<HTMLElement>('page')
/** What has focus once the dish panel closes: the dish shown last, or Add dishes when it was taken off. */
let focusNext = ''
watch(dishId, (id) => id && (focusNext = `[data-menu-dish-change="${id}"]`))
const findFocusAfterDish = () => page.value?.querySelector<HTMLElement>(focusNext)

function takeDishOff(taken: { id: string }) {
  focusNext = '[data-menu-add]'
  panel.value = null
  void takeOff(taken.id)
}

async function deleteMenu() {
  if (await remove()) await router.replace('/menus')
  else confirming.value = false
}
</script>

<template>
  <div ref="page" data-menu-page>
    <p v-if="status === 'loading'" class="p-4 text-ink-muted md:p-6">Loading the menu…</p>

    <div v-else-if="status === 'failed'" class="max-w-xl space-y-3 p-4 md:p-6">
      <AppAlert :title="missing ? 'No such menu' : 'Could not load the menu'" data-menu-failed>{{ problem }}</AppAlert>
      <RouterLink v-if="missing" to="/menus" class="inline-flex min-h-(--kf-target) items-center underline">Back to menus</RouterLink>
      <AppButton v-else variant="secondary" label="Try again" @click="load" />
    </div>

    <template v-else-if="menu">
      <header class="bg-tint px-4 pt-2 pb-4 md:px-6 lg:px-10 lg:pt-6.5 lg:pb-7.5" data-menu-header>
        <div class="flex items-center gap-1">
          <RouterLink to="/menus" class="mr-auto -ml-1 inline-flex min-h-(--kf-target) items-center gap-1 text-[0.9375rem] font-semibold text-primary no-underline">
            <AppIcon name="lucide:chevron-left" class="size-4.5" aria-hidden="true" />Menus
          </RouterLink>
          <template v-if="!wide">
            <AppIconButton full icon="lucide:plus" label="Add dishes" :disabled="!online" data-menu-add @click="openPanel({ kind: 'add' })" />
            <AppMenu label="More for this menu" :items="menuItems">
              <template #trigger><AppIconButton full icon="lucide:ellipsis" label="More for this menu" /></template>
            </AppMenu>
          </template>
        </div>
        <h1 class="text-[2rem] leading-[1.12] font-extrabold tracking-[-0.025em] [overflow-wrap:anywhere] lg:mt-0.5 lg:text-[2.875rem]" data-menu-title>{{ menu.name }}</h1>
        <p class="mt-1.5 text-base font-semibold text-cook-text lg:mt-2 lg:text-lg" data-menu-when>{{ formatMenuWhen(menu.date, menu.serveTime, today) }}</p>
        <p v-if="facts" class="mt-0.5 text-[0.9375rem] lg:mt-1 lg:text-base" data-menu-facts>{{ facts }}</p>
        <div v-if="wide" class="mt-4.5 flex flex-wrap items-center gap-2">
          <AppButton icon="lucide:plus" label="Add dishes" :disabled="!online" data-menu-add @click="openPanel({ kind: 'add' })" />
          <AppMenu label="More for this menu" :items="menuItems">
            <template #trigger><AppIconButton full icon="lucide:ellipsis" label="More for this menu" /></template>
          </AppMenu>
        </div>
      </header>

      <div class="space-y-4 px-4 pt-4 pb-8 md:px-6 lg:px-10 lg:pt-5">
        <p v-if="!online" class="text-ink-muted" data-menu-offline>{{ needsConnection }}</p>
        <MenuBand v-if="nextStep" :step="nextStep" />
        <p v-if="menu.dishes.length === 0" class="text-ink-muted" data-menu-no-dishes>No dishes yet.</p>
        <MenuBars v-else-if="wide" :menu="menu" :now="now" :online="online" :open-dish-id="dishId" @change="(id) => openPanel({ kind: 'dish', id })" />
        <MenuSchedule v-else :menu="menu" :now="now" :online="online" @change="(id) => openPanel({ kind: 'dish', id })" />
      </div>

      <AddRecipesPanel
        v-model:open="adding"
        title="Add dishes"
        :into="menu.name"
        :held="held"
        :add="(recipe) => addDish(recipe.id)"
        add-tells-why
        :take-out="takeOutRecipe"
        :offline="needsConnection"
        :disabled="!online"
      />
      <MenuDishPanel v-model:open="changing" :dish="dish" :starts-at="startsAt" :online="online" :save="setScale" :focus-after-close="findFocusAfterDish" @take-off="takeDishOff" />
      <MenuFormPanel
        v-model:open="editing"
        :menu="{ name: menu.name, date: menu.date, serveTime: menu.serveTime, people: menu.people }"
        :online="online"
        :save="edit"
      />
      <AppDialog v-if="confirming" :open="true" :title="`Delete ${menu.name}?`" @update:open="(now) => !now && (confirming = false)">
        <p data-menu-delete-confirm>Its recipes stay.</p>
        <template #actions>
          <AppButton variant="secondary" label="Keep it" @click="confirming = false" />
          <AppButton label="Delete" :loading="deleting" :disabled="!online" data-menu-delete-yes @click="deleteMenu" />
        </template>
      </AppDialog>
    </template>
  </div>
</template>
