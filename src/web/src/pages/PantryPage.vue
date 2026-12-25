<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, shallowRef, useTemplateRef, watch } from 'vue'
import type { PantryAmount, PantryStockDetail, StockState } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { useLiveStore } from '@/features/live/useLiveStore'
import { checkModelAvailable } from '@/features/models/modelUsageSource'
import PantryAddBox from '@/features/pantry/PantryAddBox.vue'
import PantryAddLocationForm from '@/features/pantry/PantryAddLocationForm.vue'
import { isSameStock } from '@/features/pantry/pantryFoods'
import PantryItemPanel from '@/features/pantry/PantryItemPanel.vue'
import PantryLocationSection from '@/features/pantry/PantryLocationSection.vue'
import PantryLocationsDialog from '@/features/pantry/PantryLocationsDialog.vue'
import PantryLowLine from '@/features/pantry/PantryLowLine.vue'
import { describeLowLine } from '@/features/pantry/pantryLowLine'
import PantryPhotoSheet from '@/features/pantry/PantryPhotoSheet.vue'
import PantryScanSheet from '@/features/pantry/PantryScanSheet.vue'
import { needsConnection } from '@/features/pantry/pantrySource'
import { listTiles } from '@/features/pantry/pantryTiles'
import PantryUseFirst from '@/features/pantry/PantryUseFirst.vue'
import { usePantry } from '@/features/pantry/usePantry'
import { useStateSteps } from '@/features/pantry/useStateSteps'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import { useToday } from '@/features/tonight/useToday'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { shareDrawnFirst } from '@/ui/drawnFirst'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'

const online = useOnline()
const {
  pantry,
  status,
  problem,
  load,
  follow,
  refresh,
  addLocation,
  reorderLocations,
  renameLocation,
  removeLocation,
  setAmount,
  setUseBy,
  linkStock,
  removeStock,
  putBack,
  tryMove,
} = usePantry()
const shopping = useShoppingList()
const toast = useAppToast()
useErrorToast(() => (status.value === 'ready' ? problem.value : null))
useErrorToast(() => (shopping.status.value === 'ready' ? shopping.problem.value : null))
const { readState, findNextState, step, choose, flush } = useStateSteps()
const live = useLiveStore()
let unfollow: (() => unknown)[] = []

const wide = useMediaQuery('(min-width: 48rem)')
const working = ref(false)
const managing = ref(false)
const addingLocation = ref(false)
const photographing = ref(false)
const receipting = ref(false)
const scanning = ref(false)
/** Null until the server has said whether there is a model, so no button shows and then changes. */
const modelOffered = ref<boolean | null>(null)
const addBox = useTemplateRef<InstanceType<typeof PantryAddBox>>('addBox')
const page = useTemplateRef<HTMLElement>('page')

const locations = computed(() => pantry.value?.locations ?? [])
const stocks = computed(() => locations.value.flatMap((location) => location.stock))
const locked = computed(() => working.value || !online.value)
const today = useToday(() => {})
const tiles = computed(() => (pantry.value ? listTiles(pantry.value, today.value) : []))
const shoppingList = computed(() => (shopping.status.value === 'ready' ? shopping.list.value : null))
const lowLine = computed(() => (pantry.value ? describeLowLine(pantry.value, shoppingList.value) : null))

const openId = ref<string | null>(null)
const panelOpen = ref(false)
const openStock = computed(() => stocks.value.find((stock) => stock.id === openId.value))
/** The item the panel names; it stays while the panel slides away. */
const panelStock = shallowRef<PantryStockDetail | null>(null)
watch(openStock, (stock) => {
  if (stock) panelStock.value = stock
  else panelOpen.value = false
})
const panelDue = computed(() => tiles.value.find((tile) => tile.id === panelStock.value?.id))
const onList = computed(() => {
  const stock = panelStock.value
  if (!stock) return false
  return (shoppingList.value?.aisles ?? []).some((group) => group.items.some((item) => isSameStock(stock, { foodId: item.foodId, name: item.text })))
})

const drawnFirst = computed(() => shareDrawnFirst(locations.value.map((location) => location.stock.length)))
const selectedId = computed(() => (panelOpen.value ? openId.value : null))

const pantryMenu = computed<MenuItem[]>(() => [
  ...(modelOffered.value
    ? [
        { label: 'From a receipt', disabled: !online.value, data: { 'data-pantry-receipt': '' } as Record<string, string>, onSelect: () => (receipting.value = true) },
        { label: 'Scan a barcode', disabled: !online.value, data: { 'data-pantry-scan-open': '' } as Record<string, string>, onSelect: () => (scanning.value = true) },
      ]
    : []),
  { label: 'Add a location', disabled: !online.value, onSelect: () => (addingLocation.value = true) },
  { label: 'Manage locations', onSelect: () => (managing.value = true) },
])
/** The one way in by picture: a photo when there is a model to read it, else a barcode. */
const scanOrPhoto = computed(() =>
  modelOffered.value === null
    ? null
    : modelOffered.value
      ? { label: 'From a photo', icon: 'lucide:camera' as const, data: { 'data-pantry-photo': '' }, open: (): void => void (photographing.value = true) }
      : { label: 'Scan a barcode', icon: 'lucide:scan-barcode' as const, data: { 'data-pantry-scan-open': '' }, open: (): void => void (scanning.value = true) },
)

async function run(action: () => Promise<boolean>) {
  working.value = true
  try {
    return await action()
  } finally {
    working.value = false
  }
}

const find = (selector: string) => page.value?.querySelector<HTMLElement>(selector)
const findRowButton = (stockId: string) => find(`[data-pantry-stock][data-stock-id="${stockId}"] [data-pantry-open]`)
/** Where an item is added from: the field on a wide screen, else the + button. */
const findAddTarget = (): Pick<HTMLElement, 'focus'> | null | undefined => (wide.value ? { focus: () => addBox.value?.focus() } : find('[data-pantry-add-open]'))

let openedFromTile = false
let findAfterPanel: (() => Pick<HTMLElement, 'focus'> | null | undefined) | null = null
const focusAfterPanel = () => {
  if (findAfterPanel) return findAfterPanel()
  const id = openId.value
  if (!id) return findAddTarget()
  return (openedFromTile ? find(`[data-pantry-tile][data-stock-id="${id}"]`) : null) ?? findRowButton(id) ?? findAddTarget()
}

function openPanel(stockId: string, fromTile = false) {
  flush()
  findAfterPanel = null
  openedFromTile = fromTile
  openId.value = stockId
  panelStock.value = openStock.value ?? null
  panelOpen.value = true
}

/** Where focus goes once the item's row has left: the next row of its location, else the one before, else where items are added. */
function keepPlaceOf(locationId: string, stockId: string) {
  const ids = [...(page.value?.querySelectorAll<HTMLElement>(`[data-pantry-location][data-location-id="${locationId}"] [data-pantry-stock]`) ?? [])].map(
    (row) => row.dataset.stockId!,
  )
  const at = ids.indexOf(stockId)
  const candidates = [...ids.slice(at + 1), ...ids.slice(0, at).reverse()]
  return () => candidates.map(findRowButton).find(Boolean) ?? findAddTarget()
}

const findLocationOf = (stockId: string) => locations.value.find((location) => location.stock.some((stock) => stock.id === stockId))

async function removeItem() {
  const stock = openStock.value
  const location = stock && findLocationOf(stock.id)
  if (!location || working.value) return
  findAfterPanel = keepPlaceOf(location.id, stock.id)
  if (!(await run(() => removeStock(stock.id)))) {
    findAfterPanel = null
    return
  }
  panelOpen.value = false
  toast.offerUndo(`Removed ${stock.name} from ${location.name}.`, () => putBack(location.id, stock))
}

async function moveItem(toId: string) {
  const stock = openStock.value
  const from = stock && findLocationOf(stock.id)
  const to = locations.value.find((location) => location.id === toId)
  if (!from || !to || working.value) return
  working.value = true
  const failure = await tryMove(stock.id, to.id).finally(() => (working.value = false))
  if (failure) toast.fail(failure)
  else toast.offerUndo(`Moved ${stock.name} to ${to.name}.`, () => tryMove(stock.id, from.id))
}

const saveAmount = (amount: PantryAmount | null) => panelStock.value && run(() => setAmount(panelStock.value!.id, amount))
const saveUseBy = (stockId: string, useBy: string | null) => run(() => setUseBy(stockId, useBy))
const link = (stockId: string, foodId: string) => run(() => linkStock(stockId, foodId))
const changeState = (state: StockState) => panelStock.value && choose(panelStock.value.id, state)

async function addToShopping(names: string[]) {
  if (working.value) return
  working.value = true
  let added = 0
  try {
    for (const name of names) {
      if (!(await shopping.addByHand(name))) break
      added += 1
    }
  } finally {
    working.value = false
  }
  if (added > 0) toast.say(added === 1 ? `Added ${names[0]!.toLowerCase()} to the shopping list.` : `Added ${added} items to the shopping list.`)
}

async function addNewLocation(name: string, done: () => void) {
  const first = locations.value.length === 0
  if (await run(() => addLocation(name))) {
    done()
    addingLocation.value = false
    if (!first) return
    await nextTick()
    findAddTarget()?.focus()
  }
}

watch(addingLocation, () => (problem.value = null))

onMounted(() => {
  unfollow = [follow(), shopping.follow()]
  void load()
  void shopping.load()
  void checkModelAvailable().then((offered) => (modelOffered.value = offered))
})
onBeforeUnmount(() => unfollow.forEach((stop) => stop()))
watch(online, (now) => {
  if (!now) return
  if (status.value !== 'ready') void load()
  if (shopping.status.value !== 'ready') void shopping.load()
})
</script>

<template>
  <div ref="page" class="px-4 pt-6 pb-6 md:px-6 lg:px-10 lg:pt-9 lg:pb-12" data-pantry-page>
    <h1 v-if="status !== 'ready' || locations.length === 0" class="text-[2.25rem] lg:text-[2.875rem]">Pantry</h1>
    <p v-if="!online && status !== 'ready'" class="mt-4 text-ink-muted" data-pantry-offline>{{ needsConnection }}</p>

    <template v-else>
      <p v-if="status === 'loading' || status === 'idle'" class="mt-4 text-ink-muted">Loading the pantry…</p>

      <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
        <AppAlert title="Could not load the pantry" data-pantry-failed>{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>

      <div v-else-if="locations.length === 0" class="mt-4 space-y-4 sm:max-w-xl">
        <PantryAddLocationForm :working="working" :offline="!online" @add="(name, done) => addNewLocation(name, done)" />
      </div>

      <template v-else>
        <header class="flex items-center gap-2 md:gap-3.5">
          <h1 class="mr-auto text-[2.25rem] lg:text-[2.875rem]">Pantry</h1>
          <PantryAddBox
            ref="addBox"
            class="md:max-w-95 md:flex-1"
            :locations="locations"
            :locked="locked"
            :run="run"
            @closed="find('[data-pantry-add-open]')?.focus()"
          />
          <template v-if="scanOrPhoto">
            <AppButton v-if="wide" :icon="scanOrPhoto.icon" :disabled="!online" v-bind="scanOrPhoto.data" @click="scanOrPhoto.open"
              ><span class="sr-only lg:not-sr-only">{{ scanOrPhoto.label }}</span></AppButton
            >
            <AppIconButton v-else full :icon="scanOrPhoto.icon" :label="scanOrPhoto.label" :disabled="!online" v-bind="scanOrPhoto.data" @click="scanOrPhoto.open" />
          </template>
          <AppIconButton v-if="!wide" full variant="primary" icon="lucide:plus" label="Add an item" :disabled="!online" data-pantry-add-open @click="addBox?.openFull()" />
          <AppMenu label="More for the pantry" :items="pantryMenu">
            <template #trigger>
              <AppIconButton icon="lucide:ellipsis" label="More for the pantry" :disabled="!online" />
            </template>
          </AppMenu>
        </header>

        <div class="mt-4 space-y-6 md:mt-5 md:space-y-8">
          <p v-if="!online" class="text-ink-muted" data-pantry-offline>{{ needsConnection }}</p>
          <p v-else-if="live.late" class="flex items-center gap-3 text-ink-muted" data-pantry-live-down>
            Changes from others may be late.
            <AppButton variant="quiet" label="Refresh" data-pantry-refresh @click="refresh" />
          </p>

          <PantryUseFirst :tiles="tiles" :selected-id="selectedId" @open="(id) => openPanel(id, true)" />

          <div class="grid grid-cols-1 items-start gap-x-8 gap-y-6 md:grid-cols-[repeat(auto-fill,minmax(max(11.25rem,calc((100%-4rem)/3)),1fr))]">
            <PantryLocationSection
              v-for="(location, at) in locations"
              :key="location.id"
              :location="location"
              :read-state="readState"
              :find-next-state="findNextState"
              :selected-id="selectedId"
              :keep="openId"
              :drawn-first="drawnFirst[at]!"
              :offline="!online"
              @open="openPanel"
              @step="step"
            />
          </div>

          <PantryLowLine v-if="lowLine" :line="lowLine" :disabled="locked" @add="addToShopping" />
        </div>

        <PantryItemPanel
          v-if="panelStock"
          v-model:open="panelOpen"
          :stock="panelStock"
          :state="readState(panelStock)"
          :locations="locations"
          :due="panelDue"
          :on-list="onList"
          :offline="!online"
          :busy="working"
          :save-use-by="saveUseBy"
          :link="link"
          :focus-after-close="focusAfterPanel"
          @state="changeState"
          @amount="saveAmount"
          @move="moveItem"
          @add-to-shopping="addToShopping([panelStock.name])"
          @remove="removeItem"
        />
        <AppDialog v-model:open="addingLocation" title="Add a location">
          <div class="space-y-3">
            <PantryAddLocationForm :working="working" :offline="!online" @add="(name, done) => addNewLocation(name, done)" />
          </div>
        </AppDialog>
        <PantryPhotoSheet v-model:open="photographing" :locations="locations" />
        <PantryPhotoSheet v-model:open="receipting" mode="receipt" :locations="locations" />
        <PantryScanSheet v-model:open="scanning" :locations="locations" />
        <PantryLocationsDialog
          v-model:open="managing"
          :locations="locations"
          :locked="locked"
          @rename="(id, next) => run(() => renameLocation(id, next))"
          @move="(ids) => run(() => reorderLocations(ids))"
          @remove="(id) => run(() => removeLocation(id))"
        />
      </template>
    </template>
  </div>
</template>
