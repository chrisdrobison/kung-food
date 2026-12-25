<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import type { ShoppingItemDetail } from '@/api'
import type { UnitSystem } from '@/kitchen'
import { useOnline } from '@/features/export/useOnline'
import { useLiveStore } from '@/features/live/useLiveStore'
import { usePantry } from '@/features/pantry/usePantry'
import MealPicture from '@/features/planning/MealPicture.vue'
import { listCheckedForPantry } from '@/features/shopping/checkedForPantry'
import { stockAsHad } from '@/features/shopping/haveAlready'
import LowFoodChips from '@/features/shopping/LowFoodChips.vue'
import { findPantryState, listLowFoods } from '@/features/shopping/lowFoods'
import PutAwayPanel from '@/features/shopping/PutAwayPanel.vue'
import ShoppingAddBox from '@/features/shopping/ShoppingAddBox.vue'
import { listRecipes } from '@/features/shopping/shoppingAmount'
import type { TypedAmount } from '@/features/shopping/shoppingAmountText'
import ShoppingCart from '@/features/shopping/ShoppingCart.vue'
import { findNextDinners, formatDinnerDay, groupByDinner } from '@/features/shopping/shoppingDinners'
import ShoppingGroup from '@/features/shopping/ShoppingGroup.vue'
import ShoppingItemPanel from '@/features/shopping/ShoppingItemPanel.vue'
import ShoppingItemRow from '@/features/shopping/ShoppingItemRow.vue'
import { keepShoppingSort, readShoppingSort } from '@/features/shopping/shoppingSort'
import { needsConnection } from '@/features/shopping/shoppingSource'
import { groupByType } from '@/features/shopping/shoppingTypes'
import { keepShoppingUnits, readShoppingUnits } from '@/features/shopping/shoppingUnits'
import { useDinnerPlan } from '@/features/shopping/useDinnerPlan'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppLongRows from '@/ui/AppLongRows.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { shareDrawnFirst } from '@/ui/drawnFirst'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'
import { usePublishedHeight } from '@/ui/usePublishedHeight'

const online = useOnline()
const toast = useAppToast()
const {
  list,
  status,
  problem,
  fromDevice,
  syncedAt,
  waiting,
  dropped,
  forgetDropped,
  load,
  follow,
  refresh,
  addByHand,
  setChecked,
  changeAmount,
  removeItem,
  removeRecipe,
  clearChecked,
} = useShoppingList()
useErrorToast(() => (status.value === 'ready' ? problem.value : null))
const pantry = usePantry()
useErrorToast(() => (pantry.status.value === 'ready' ? pantry.problem.value : null))
const live = useLiveStore()
let unfollow: (() => unknown)[] = []

const desktop = useMediaQuery('(min-width: 64rem)')
const system = ref<UnitSystem>(readShoppingUnits())
watch(system, keepShoppingUnits)
const sort = ref(readShoppingSort())
watch(sort, keepShoppingSort)
const sortOptions = [
  { label: 'By type', value: 'type' },
  { label: 'By dinner', value: 'dinner' },
]

const text = ref('')
const working = ref(false)
const announcement = ref('')
const page = ref<HTMLElement | null>(null)
const dock = ref<HTMLElement | null>(null)
// What stands at the foot of a phone's screen has to stay clear of the dock.
usePublishedHeight('--kf-dock-height', dock)

const lastInStep = computed(() =>
  syncedAt.value ? new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(syncedAt.value)) : null,
)

const items = computed(() => (list.value?.aisles ?? []).flatMap((group) => group.items))
const toBuy = computed(() => items.value.filter((item) => !item.checked))
const inCart = computed(() => items.value.filter((item) => item.checked))
const checkedFoods = computed(() => listCheckedForPantry(items.value))
const lowFoods = computed(() => (online.value ? listLowFoods(pantry.pantry.value, items.value) : []))

const openId = ref<string | null>(null)
const panelOpen = ref(false)
const putting = ref(false)
const cartOpen = ref(false)

const dinnerPlan = useDinnerPlan(computed(() => sort.value === 'dinner' || panelOpen.value))
const types = computed(() =>
  groupByType(list.value?.aisles ?? [], (group) => group.items.filter((item) => !item.checked)),
)
const drawnFirst = computed(() => shareDrawnFirst(types.value.map((type) => type.things.length)))
const byDinner = computed(() => groupByDinner(toBuy.value, dinnerPlan.meals.value, dinnerPlan.today.value))

function describePantryShortage(item: ShoppingItemDetail) {
  const state = findPantryState(pantry.pantry.value, { foodId: item.foodId, name: item.text })
  return state === 'Low' || state === 'Out' ? `${state} in the pantry` : null
}

const openItem = computed(() => items.value.find((item) => item.id === openId.value))
/** The item the panel names; it stays while the panel slides away. */
const panelItem = shallowRef<ShoppingItemDetail | null>(null)
watch(openItem, (item) => {
  if (item) panelItem.value = item
  else panelOpen.value = false
})
const panelRecipes = computed(() => {
  if (!panelItem.value) return []
  const meals = dinnerPlan.meals.value
  const today = dinnerPlan.today.value
  const next = findNextDinners(meals ?? [], today)
  return listRecipes(panelItem.value).map((recipe) => ({ ...recipe, day: meals ? formatDinnerDay(next.get(recipe.id)?.day, today) : null }))
})

const listMenu = computed((): MenuItem[] => [
  ...(desktop.value
    ? []
    : [
        {
          label: sort.value === 'type' ? 'Sort by dinner' : 'Sort by type',
          data: { 'data-shopping-sort': '' },
          onSelect: () => (sort.value = sort.value === 'type' ? 'dinner' : 'type'),
        },
      ]),
  {
    label: system.value === 'us' ? 'Show metric units' : 'Show US units',
    onSelect: () => (system.value = system.value === 'us' ? 'metric' : 'us'),
  },
  ...(inCart.value.length > 0
    ? [{ label: 'Empty the cart', disabled: working.value || !online.value, data: { 'data-shopping-clear': '' }, onSelect: () => void run(clearChecked) }]
    : []),
])

async function run(action: () => Promise<boolean>) {
  working.value = true
  try {
    return await action()
  } finally {
    working.value = false
  }
}

async function add(typed = text.value) {
  if (!typed.trim()) return
  if ((await run(() => addByHand(typed))) && typed === text.value) text.value = ''
}

const findRow = (itemId: string) => page.value?.querySelector<HTMLElement>(`[data-shopping-item][data-item-id="${itemId}"]`)
const findAddField = () => page.value?.querySelector<HTMLElement>('input[name="shopping-item"]')

/**
 * Where focus goes once the item's row has left: the same control of the row if it stayed, else of the next, else of the one before,
 * else the field to add an item. It is asked before the row leaves and answers afterwards.
 */
function keepPlaceOf(itemId: string, control: string) {
  const row = findRow(itemId)
  const cart = row?.closest('[data-shopping-cart]') ?? null
  const rows = [...(page.value?.querySelectorAll<HTMLElement>('[data-shopping-item]') ?? [])].filter((each) => each.closest('[data-shopping-cart]') === cart)
  const at = row ? rows.indexOf(row) : -1
  const ids = rows.map((each) => each.dataset.itemId!)
  const candidates = at < 0 ? [itemId] : [itemId, ...ids.slice(at + 1), ...ids.slice(0, at).reverse()]
  return () => {
    for (const id of candidates) {
      const found = findRow(id)
      if (found && (found.closest('[data-shopping-cart]') === null) === (cart === null)) return found.querySelector<HTMLElement>(control)
    }
    return findAddField()
  }
}

const checkControl = '[data-shopping-check] [role="checkbox"]'
const menuControl = '[data-shopping-menu]'

async function check(item: ShoppingItemDetail, checked: boolean) {
  const row = findRow(item.id)
  const held = row?.contains(document.activeElement)
  const findNext = keepPlaceOf(item.id, checkControl)
  const done = run(() => setChecked(item.id, checked))
  await nextTick()
  if (row && !row.isConnected) {
    announcement.value = checked ? `${item.text} is in the cart.` : `${item.text} is back on the list.`
    if (held) findNext()?.focus()
  }
  await done
}

let findAfterPanel: (() => HTMLElement | null | undefined) | null = null
const focusAfterPanel = () => (findAfterPanel ? findAfterPanel() : openId.value ? findRow(openId.value)?.querySelector<HTMLElement>(menuControl) : findAddField())

function openPanel(itemId: string) {
  findAfterPanel = null
  openId.value = itemId
  panelItem.value = openItem.value ?? null
  panelOpen.value = true
}

function saveAmount(amount: TypedAmount | null) {
  if (panelItem.value) void changeAmount(panelItem.value.id, amount)
}

async function takeOff(recipeId: string) {
  if (!openId.value) return
  findAfterPanel = keepPlaceOf(openId.value, menuControl)
  if (!(await run(() => removeRecipe(recipeId)))) findAfterPanel = null
}

async function takeOffTheList(itemId: string) {
  findAfterPanel = keepPlaceOf(itemId, menuControl)
  panelOpen.value = false
  await run(() => removeItem(itemId))
}

async function markAsHad() {
  const item = openItem.value
  if (!item || working.value) return
  const had = await run(async () => {
    const answer = await stockAsHad(item, pantry)
    if (!answer) {
      if (pantry.status.value !== 'ready') toast.fail(pantry.problem.value ?? 'The pantry could not be read.')
      return false
    }
    findAfterPanel = keepPlaceOf(item.id, menuControl)
    panelOpen.value = false
    if (!(await removeItem(item.id))) return false
    toast.say(answer.words)
    return true
  })
  if (!had) findAfterPanel = null
}

function startPuttingAway() {
  panelOpen.value = false
  putting.value = true
}

const focusAfterPutting = () => page.value?.querySelector<HTMLElement>('[data-shopping-put-away]') ?? findAddField()

onMounted(() => {
  unfollow = [follow(), pantry.follow()]
  void load()
  if (online.value) void pantry.load()
})
onBeforeUnmount(() => unfollow.forEach((stop) => stop()))
watch(online, (now) => {
  if (!now) return
  if (status.value !== 'ready') void load()
  void pantry.load()
})
</script>

<template>
  <div
    ref="page"
    :class="
      desktop
        ? 'px-10 pt-9 pb-12'
        : 'flex min-h-[calc(100dvh-var(--kf-tabs-height,calc(5rem+env(safe-area-inset-bottom))))] flex-col mb-[calc(var(--kf-tabs-height,calc(5rem+env(safe-area-inset-bottom)))-5rem-env(safe-area-inset-bottom))]'
    "
    data-shopping-page
  >
    <template v-if="status !== 'ready'">
      <div class="space-y-4" :class="desktop ? '' : 'px-5 pt-6'">
        <h1 class="text-[2.25rem] lg:text-[2.875rem]">Shopping</h1>
        <p v-if="!online" class="text-ink-muted" data-shopping-offline>{{ needsConnection }}</p>
        <p v-else-if="status === 'loading' || status === 'idle'" class="text-ink-muted">Loading the shopping list…</p>
        <div v-else class="space-y-3 sm:max-w-xl">
          <AppAlert title="Could not load the shopping list" data-shopping-failed>{{ problem }}</AppAlert>
          <AppButton variant="secondary" label="Try again" @click="load" />
        </div>
      </div>
    </template>

    <template v-else>
      <header :class="desktop ? '' : 'bg-tint px-5 pt-6 pb-3.5'">
        <div class="flex flex-wrap items-center gap-x-4 gap-y-2">
          <h1 class="text-[2.25rem] lg:text-[2.875rem]">Shopping</h1>
          <p class="flex-1 text-right text-[1.0625rem] font-semibold whitespace-nowrap lg:text-left" data-shopping-count>
            <template v-if="items.length > 0">{{ toBuy.length }} left</template>
          </p>
          <AppSegmentedControl v-if="desktop && items.length > 0" v-model="sort" label="Sort the list" :options="sortOptions" nowrap data-shopping-sort-control />
          <AppMenu v-if="items.length > 0" label="More for the shopping list" :items="listMenu" />
        </div>
        <div
          v-if="!desktop && items.length > 0"
          role="progressbar"
          aria-label="Shopping done"
          :aria-valuemin="0"
          :aria-valuemax="items.length"
          :aria-valuenow="inCart.length"
          class="mt-3 h-2 overflow-hidden rounded-full bg-line"
          data-shopping-progress
        >
          <div class="h-full rounded-full bg-primary" :style="{ width: `${(inCart.length / items.length) * 100}%` }" />
        </div>
        <div v-if="!online" class="mt-2 flex items-center gap-2 font-semibold text-tone-caution-ink">
          <AppIcon name="lucide:wifi-off" class="size-5 shrink-0" aria-hidden="true" />
          <p role="status" data-shopping-offline data-shopping-device-copy>No signal. Your ticks are kept.</p>
          <AppInfo label="About working with no signal">
            <p>Last in step {{ lastInStep }}. Putting away, We have it already, taking a recipe off and emptying the cart need a connection.</p>
          </AppInfo>
        </div>
      </header>

      <div class="flex-1" :class="desktop ? '' : 'px-5 pt-3 pb-5'">
        <div v-if="desktop" class="mt-5 flex flex-wrap items-start gap-4">
          <ShoppingAddBox v-model="text" class="w-full max-w-115" :loading="working" :quiet="items.length > 0 && toBuy.length === 0" @add="add()" />
          <LowFoodChips :foods="lowFoods" class="min-w-0 flex-1" @add="add" />
        </div>

        <div class="space-y-3" :class="desktop ? 'mt-4' : ''">
          <p v-if="online && fromDevice" class="text-ink-muted" data-shopping-device-copy>
            Could not reach Kung Food: this is this device's copy, last in step {{ lastInStep }}.
          </p>
          <p v-else-if="online && live.late" class="flex items-center gap-3 text-ink-muted" data-shopping-live-down>
            Changes from others may be late.
            <AppButton variant="quiet" label="Refresh" data-shopping-refresh @click="refresh" />
          </p>
          <p v-if="waiting > 0" class="text-ink-muted" data-shopping-waiting :data-count="waiting">
            {{ waiting === 1 ? '1 change is' : `${waiting} changes are` }} waiting to be sent.
          </p>
          <AppAlert v-if="dropped.length > 0" title="Some changes were not sent" data-shopping-dropped>
            <ul class="list-disc pl-5">
              <li v-for="(change, index) in dropped" :key="index" data-shopping-dropped-change>{{ change.label }}: {{ change.reason }}</li>
            </ul>
            <AppButton variant="quiet" label="Dismiss" data-shopping-dropped-dismiss @click="forgetDropped" />
          </AppAlert>
        </div>

        <div v-if="toBuy.length > 0" class="grid grid-cols-[repeat(auto-fill,minmax(17rem,1fr))] items-start gap-x-10 gap-y-6" :class="desktop ? 'mt-8' : ''">
          <template v-if="sort === 'type'">
            <ShoppingGroup v-for="(type, at) in types" :key="type.title" :title="type.title" :left="type.things.length">
              <AppLongRows v-slot="{ item }" :items="type.things" :label="(item) => item.text" :first="drawnFirst[at]" :keep="openId" remember="shopping">
                <ShoppingItemRow
                  :item="item"
                  :system="system"
                  :recipes="listRecipes(item)"
                  :words="describePantryShortage(item)"
                  :selected="panelOpen && openId === item.id"
                  @check="(checked) => check(item, checked)"
                  @open="openPanel(item.id)"
                />
              </AppLongRows>
            </ShoppingGroup>
          </template>
          <template v-else>
            <ShoppingGroup v-for="dinner in byDinner.dinners" :key="dinner.recipeId" :title="dinner.title" :line="dinner.day" :left="dinner.things.length">
              <template #picture>
                <span class="size-11 shrink-0 overflow-hidden rounded-[10px]">
                  <MealPicture :recipe-id="dinner.recipeId" :title="dinner.title" :photo="dinner.meal?.photo ?? dinnerPlan.photos.value.get(dinner.recipeId)" />
                </span>
              </template>
              <ShoppingItemRow
                v-for="{ item, also } in dinner.things"
                :key="item.id"
                :item="item"
                :system="system"
                :words="also.length > 0 ? `Also ${also.join(', ')}` : null"
                :selected="panelOpen && openId === item.id"
                @check="(checked) => check(item, checked)"
                @open="openPanel(item.id)"
              />
            </ShoppingGroup>
            <ShoppingGroup v-if="byDinner.rest.length > 0" title="Everything else" :left="byDinner.rest.length">
              <AppLongRows v-slot="{ item }" :items="byDinner.rest" :label="(item) => item.text" :keep="openId" remember="shopping">
                <ShoppingItemRow
                  :item="item"
                  :system="system"
                  :selected="panelOpen && openId === item.id"
                  @check="(checked) => check(item, checked)"
                  @open="openPanel(item.id)"
                />
              </AppLongRows>
            </ShoppingGroup>
          </template>
        </div>
        <div v-else-if="inCart.length > 0" class="space-y-4 pt-6 pb-2" data-shopping-done-all>
          <h2 class="text-[1.75rem]">That’s everything</h2>
          <AppButton icon="lucide:refrigerator" label="Put it all away" :disabled="working || !online" data-shopping-put-all @click="startPuttingAway" />
        </div>
        <p v-else class="pt-4 text-ink-muted" data-shopping-empty>Nothing to buy.</p>

        <LowFoodChips v-if="!desktop" :foods="lowFoods" class="mt-5" @add="add" />

        <ShoppingCart v-if="desktop && inCart.length > 0" v-model:open="cartOpen" class="mt-9" :count="inCart.length" :docked="false" :disabled="working || !online" @put-away="startPuttingAway">
          <AppLongRows v-slot="{ item }" :items="inCart" :label="(item) => item.text" :keep="openId" remember="shopping">
            <ShoppingItemRow
              :item="item"
              :system="system"
              :recipes="listRecipes(item)"
              :selected="panelOpen && openId === item.id"
              @check="(checked) => check(item, checked)"
              @open="openPanel(item.id)"
            />
          </AppLongRows>
        </ShoppingCart>
      </div>

      <div
        v-if="!desktop"
        ref="dock"
        class="bottom-(--kf-tabs-height,calc(5rem+env(safe-area-inset-bottom))) z-10 border-t border-line bg-ground px-5 pt-1 pb-3 [@media(min-height:37.5rem)]:sticky"
        data-shopping-dock
      >
        <ShoppingCart v-if="inCart.length > 0" v-model:open="cartOpen" class="pb-1" :count="inCart.length" docked :disabled="working || !online" @put-away="startPuttingAway">
          <AppLongRows v-slot="{ item }" :items="inCart" :label="(item) => item.text" :keep="openId" remember="shopping">
            <ShoppingItemRow
              :item="item"
              :system="system"
              :recipes="listRecipes(item)"
              :selected="panelOpen && openId === item.id"
              @check="(checked) => check(item, checked)"
              @open="openPanel(item.id)"
            />
          </AppLongRows>
        </ShoppingCart>
        <ShoppingAddBox v-model="text" :class="inCart.length > 0 ? '' : 'pt-2'" :loading="working" :quiet="items.length > 0 && toBuy.length === 0" @add="add()" />
      </div>
    </template>

    <p class="sr-only" role="status" aria-live="polite" data-shopping-announcement>{{ announcement }}</p>

    <ShoppingItemPanel
      v-if="panelItem"
      v-model:open="panelOpen"
      :item="panelItem"
      :system="system"
      :recipes="panelRecipes"
      :offline="!online"
      :busy="working"
      :focus-after-close="focusAfterPanel"
      @amount="saveAmount"
      @take-off="takeOff"
      @have="markAsHad"
      @remove="takeOffTheList(panelItem.id)"
    />
    <PutAwayPanel
      v-model:open="putting"
      :foods="checkedFoods.foods"
      :too-long="checkedFoods.tooLong"
      :empty-cart="() => run(clearChecked)"
      :focus-after-close="focusAfterPutting"
    />
  </div>
</template>
