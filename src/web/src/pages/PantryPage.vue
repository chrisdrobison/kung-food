<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { PantryAmount, PantryLocationDetail, StockState } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { useLiveStore } from '@/features/live/useLiveStore'
import { checkModelAvailable } from '@/features/models/modelUsageSource'
import PantryAddBox from '@/features/pantry/PantryAddBox.vue'
import PantryAddLocationForm from '@/features/pantry/PantryAddLocationForm.vue'
import PantryLocationSection from '@/features/pantry/PantryLocationSection.vue'
import PantryLocationsDialog from '@/features/pantry/PantryLocationsDialog.vue'
import PantryPhotoSheet from '@/features/pantry/PantryPhotoSheet.vue'
import PantryScanSheet from '@/features/pantry/PantryScanSheet.vue'
import { needsConnection } from '@/features/pantry/pantrySource'
import { usePantry } from '@/features/pantry/usePantry'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'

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
  setState,
  setAmount,
  setUseBy,
  moveStock,
  linkStock,
  removeStock,
  putBack,
} = usePantry()
const { offerUndo } = useAppToast()
useErrorToast(() => (status.value === 'ready' ? problem.value : null))
const live = useLiveStore()
let unfollow: (() => void) | null = null

const working = ref(false)
const managing = ref(false)
const addingLocation = ref(false)
const photographing = ref(false)
const receipting = ref(false)
const scanning = ref(false)
const modelOffered = ref(false)
const announcement = ref('')
const addBox = ref<InstanceType<typeof PantryAddBox> | null>(null)
const page = ref<HTMLElement | null>(null)

const locations = computed(() => pantry.value?.locations ?? [])
const locked = computed(() => working.value || !online.value)
const foodCount = computed(() => locations.value.reduce((sum, location) => sum + location.stock.length, 0))

const pantryMenu = computed<MenuItem[]>(() => [
  { label: 'Add a location', disabled: !online.value, onSelect: () => (addingLocation.value = true) },
  { label: 'Manage locations', onSelect: () => (managing.value = true) },
])

async function run(action: () => Promise<boolean>) {
  working.value = true
  try {
    return await action()
  } finally {
    working.value = false
  }
}

async function say(message: string) {
  announcement.value = ''
  await nextTick()
  announcement.value = message
}

const findRowMenus = (locationId: string) =>
  [...(page.value?.querySelectorAll<HTMLElement>(`[data-pantry-location][data-location-id="${locationId}"] [data-pantry-stock] [data-pantry-menu]`) ?? [])]

/** Takes a row out of its location and focuses the next row's menu, else the previous, else the add field. */
async function takeRowAndMoveFocus(locationId: string, stockId: string, action: () => Promise<boolean>, tell: () => void) {
  const at = locations.value.find((location) => location.id === locationId)?.stock.findIndex((stock) => stock.id === stockId) ?? 0
  if (!(await run(action))) return
  tell()
  await nextTick()
  const left = findRowMenus(locationId)
  const next = left.length > 0 ? left[Math.min(at, left.length - 1)] : undefined
  if (next) next.focus()
  else addBox.value?.focus()
}

const findStock = (stockId: string) => locations.value.flatMap((location) => location.stock).find((stock) => stock.id === stockId)
const getStockName = (stockId: string) => findStock(stockId)?.name ?? ''

function moveRow(locationId: string, stockId: string, toId: string) {
  const words = `Moved ${getStockName(stockId)} to ${locations.value.find((location) => location.id === toId)?.name}.`
  void takeRowAndMoveFocus(locationId, stockId, () => moveStock(stockId, toId), () => void say(words))
}

function removeRow(location: PantryLocationDetail, stockId: string) {
  const removed = findStock(stockId)
  if (!removed) return
  const words = `Removed ${removed.name} from ${location.name}.`
  void takeRowAndMoveFocus(location.id, stockId, () => removeStock(stockId), () => offerUndo(words, () => putBack(location.id, removed)))
}

const changeState = async (stockId: string, state: StockState) => {
  const name = getStockName(stockId)
  if (await run(() => setState(stockId, state))) void say(`${name}: ${state}.`)
}
const changeAmount = (stockId: string, amount: PantryAmount | null) => run(() => setAmount(stockId, amount))
const changeUseBy = (stockId: string, useBy: string | null) => run(() => setUseBy(stockId, useBy))

async function link(stockId: string, foodId: string, settled: (linked: boolean) => void) {
  settled(await run(() => linkStock(stockId, foodId)))
}

async function addNewLocation(name: string, done: () => void) {
  const first = locations.value.length === 0
  if (await run(() => addLocation(name))) {
    done()
    addingLocation.value = false
    if (!first) return
    await nextTick()
    addBox.value?.focus()
  }
}

watch(addingLocation, () => (problem.value = null))

onMounted(() => {
  unfollow = follow()
  void load()
  void checkModelAvailable().then((offered) => (modelOffered.value = offered))
})
onBeforeUnmount(() => unfollow?.())
watch(online, (now) => {
  if (now && status.value !== 'ready') void load()
})
</script>

<template>
  <div ref="page" class="p-4 md:p-6" data-pantry-page>
    <h1 v-if="status !== 'ready' || locations.length === 0" class="text-title font-semibold">Pantry</h1>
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
        <header class="flex flex-wrap items-center gap-x-3 gap-y-2">
          <div class="flex min-h-(--kf-control) items-center gap-3">
            <h1 class="text-title font-semibold">Pantry</h1>
            <p class="text-ink-muted" data-pantry-count>{{ foodCount }} {{ foodCount === 1 ? 'item' : 'items' }}</p>
          </div>
          <div class="ml-auto flex flex-wrap items-center gap-x-3 gap-y-2">
            <AppButton v-if="modelOffered" variant="secondary" icon="lucide:camera" :disabled="!online" data-pantry-photo @click="photographing = true"
              ><span class="sr-only lg:not-sr-only">From a photo</span></AppButton
            >
            <AppButton v-if="modelOffered" variant="secondary" icon="lucide:receipt" :disabled="!online" data-pantry-receipt @click="receipting = true"
              ><span class="sr-only lg:not-sr-only">From a receipt</span></AppButton
            >
            <AppButton v-if="online" variant="secondary" icon="lucide:scan-barcode" data-pantry-scan-open @click="scanning = true"
              ><span class="sr-only lg:hidden">Scan a barcode</span><span class="hidden lg:inline">Scan</span></AppButton
            >
            <AppMenu label="More for the pantry" :items="pantryMenu">
              <template #trigger>
                <AppIconButton icon="lucide:ellipsis" label="More for the pantry" :disabled="!online" />
              </template>
            </AppMenu>
          </div>
        </header>
        <PantryAddBox ref="addBox" class="mt-3 max-w-2xl" :locations="locations" :locked="locked" :run="run" />

        <div class="mt-4 space-y-4">
          <p v-if="!online" class="text-ink-muted" data-pantry-offline>{{ needsConnection }}</p>
          <p v-else-if="live.late" class="flex items-center gap-3 text-ink-muted" data-pantry-live-down>
            Changes from others may be late.
            <AppButton variant="quiet" label="Refresh" data-pantry-refresh @click="refresh" />
          </p>

          <div class="grid items-start gap-x-8 gap-y-6" style="grid-template-columns: repeat(auto-fill, minmax(min(18rem, 100%), 1fr))">
            <PantryLocationSection
              v-for="location in locations"
              :key="location.id"
              :location="location"
              :others="locations.filter((other) => other.id !== location.id)"
              :locked="locked"
              :offline="!online"
              @state="changeState"
              @amount="changeAmount"
              @use-by="changeUseBy"
              @link="link"
              @move="(stockId, locationId) => moveRow(location.id, stockId, locationId)"
              @remove="(stockId) => removeRow(location, stockId)"
            />
          </div>
        </div>

        <p role="status" class="sr-only" data-pantry-announce>{{ announcement }}</p>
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
