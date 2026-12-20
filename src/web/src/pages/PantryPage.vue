<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { KnownFoodDetail, PantryAmount, StockState } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { useLiveStore } from '@/features/live/useLiveStore'
import { modelIsAvailable } from '@/features/models/modelUsageSource'
import PantryAddLocationForm from '@/features/pantry/PantryAddLocationForm.vue'
import PantryFoodSearch from '@/features/pantry/PantryFoodSearch.vue'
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
import AppSelect from '@/ui/AppSelect.vue'

const PLACE_KEY = 'kf-pantry-put-in'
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
  stockFood,
  setState,
  setAmount,
  setUseBy,
  moveStock,
  removeStock,
} = usePantry()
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
const added = ref('')
const place = ref('')
const search = ref<InstanceType<typeof PantryFoodSearch> | null>(null)
const page = ref<HTMLElement | null>(null)

const locations = computed(() => pantry.value?.locations ?? [])
const locked = computed(() => working.value || !online.value)
const foodCount = computed(() => locations.value.reduce((sum, location) => sum + location.stock.length, 0))
const options = computed(() => locations.value.map((location) => ({ label: location.name, value: location.id })))
const chosen = computed(() => locations.value.find((location) => location.id === place.value) ?? locations.value[0])

const rememberedPlace = () => {
  try {
    return localStorage.getItem(PLACE_KEY) ?? ''
  } catch {
    return ''
  }
}
place.value = rememberedPlace()
watch(place, (value) => {
  try {
    localStorage.setItem(PLACE_KEY, value)
  } catch {
    // The choice then lasts only until the page closes.
  }
})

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

const rowMenus = (locationId: string) =>
  [...(page.value?.querySelectorAll<HTMLElement>(`[data-pantry-location][data-location-id="${locationId}"] [data-pantry-stock] [data-pantry-menu]`) ?? [])]

// When a row goes, focus moves to the menu of the next row, else the one before it, else the field to add a food.
async function leaving(locationId: string, stockId: string, action: () => Promise<boolean>, message: string) {
  const at = locations.value.find((location) => location.id === locationId)?.stock.findIndex((stock) => stock.id === stockId) ?? 0
  if (!(await run(action))) return
  void say(message)
  await nextTick()
  const left = rowMenus(locationId)
  const next = left.length > 0 ? left[Math.min(at, left.length - 1)] : undefined
  if (next) next.focus()
  else search.value?.focus()
}

const nameOf = (stockId: string) => locations.value.flatMap((location) => location.stock).find((stock) => stock.id === stockId)?.name ?? ''

const changeState = async (stockId: string, state: StockState) => {
  const name = nameOf(stockId)
  if (await run(() => setState(stockId, state))) void say(`${name}: ${state}.`)
}
const changeAmount = (stockId: string, amount: PantryAmount | null) => run(() => setAmount(stockId, amount))
const changeUseBy = (stockId: string, useBy: string | null) => run(() => setUseBy(stockId, useBy))

async function put(food: KnownFoodDetail) {
  const where = chosen.value
  if (!where) return
  place.value = where.id
  if (await run(() => stockFood(where.id, food.id))) {
    added.value = `Added ${food.name} to ${where.name}.`
    await nextTick()
    search.value?.focus()
  }
}

async function newLocation(name: string, done: () => void) {
  if (await run(() => addLocation(name))) {
    done()
    addingLocation.value = false
  }
}

watch(addingLocation, () => (problem.value = null))

onMounted(() => {
  unfollow = follow()
  void load()
  void modelIsAvailable().then((offered) => (modelOffered.value = offered))
})
onBeforeUnmount(() => unfollow?.())
watch(online, (now) => {
  if (now && status.value !== 'ready') void load()
})
</script>

<template>
  <div ref="page" class="p-4 md:p-6" data-pantry-page>
    <h1 v-if="status !== 'ready' || locations.length === 0" class="text-2xl font-semibold">Pantry</h1>
    <p v-if="!online && status !== 'ready'" class="mt-4 text-ink-muted" data-pantry-offline>{{ needsConnection }}</p>

    <template v-else>
      <p v-if="status === 'loading' || status === 'idle'" class="mt-4 text-ink-muted">Loading the pantry…</p>

      <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
        <AppAlert title="Could not load the pantry" data-pantry-failed>{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>

      <div v-else-if="locations.length === 0" class="mt-4 space-y-4 sm:max-w-xl">
        <AppAlert v-if="problem" data-pantry-problem>{{ problem }}</AppAlert>
        <PantryAddLocationForm :working="working" :offline="!online" @add="(name, done) => newLocation(name, done)" />
      </div>

      <template v-else>
        <header class="flex flex-wrap items-start gap-x-3 gap-y-2">
          <div class="flex min-h-(--kf-control) items-center gap-3">
            <h1 class="text-2xl font-semibold">Pantry</h1>
            <p class="text-ink-muted" data-pantry-count>{{ foodCount }} {{ foodCount === 1 ? 'food' : 'foods' }}</p>
          </div>
          <div class="order-last w-full lg:order-none lg:ml-auto lg:w-auto lg:min-w-80 lg:max-w-md lg:flex-1">
            <PantryFoodSearch
              ref="search"
              label="Add a food"
              hide-label
              action="Add"
              :action-for="(name) => `Add ${name} to ${chosen?.name}`"
              :held="chosen?.stock.map((stock) => stock.foodId) ?? []"
              :held-note="`Already in ${chosen?.name}.`"
              :locked="locked"
              @choose="put"
              @typing="added = ''"
            >
              <template #before-results>
                <AppSelect v-if="locations.length > 1" :model-value="chosen?.id ?? ''" label="Put in" :options="options" @update:model-value="place = $event" />
              </template>
            </PantryFoodSearch>
            <p role="status" class="text-sm text-ink-muted" data-pantry-added>{{ added }}</p>
          </div>
          <AppButton v-if="modelOffered" variant="secondary" icon="lucide:camera" :disabled="!online" class="ml-auto lg:ml-0" data-pantry-photo @click="photographing = true"
            ><span class="sr-only lg:not-sr-only">From a photo</span></AppButton
          >
          <AppButton v-if="modelOffered" variant="secondary" icon="lucide:receipt" :disabled="!online" data-pantry-receipt @click="receipting = true"
            ><span class="sr-only lg:not-sr-only">From a receipt</span></AppButton
          >
          <AppButton v-if="online" variant="secondary" icon="lucide:scan-barcode" :class="modelOffered ? '' : 'ml-auto lg:ml-0'" data-pantry-scan-open @click="scanning = true"
            ><span class="sr-only lg:hidden">Scan a barcode</span><span class="hidden lg:inline">Scan</span></AppButton
          >
          <AppMenu label="More for the pantry" :items="pantryMenu" :class="modelOffered || online ? '' : 'ml-auto lg:ml-0'">
            <template #trigger>
              <AppIconButton icon="lucide:ellipsis" label="More for the pantry" :disabled="!online" />
            </template>
          </AppMenu>
        </header>

        <div class="mt-4 space-y-4">
          <p v-if="!online" class="text-ink-muted" data-pantry-offline>{{ needsConnection }}</p>
          <p v-else-if="live.late" class="flex items-center gap-3 text-ink-muted" data-pantry-live-down>
            Changes from others may be late.
            <AppButton variant="quiet" label="Refresh" data-pantry-refresh @click="refresh" />
          </p>
          <AppAlert v-if="problem && !addingLocation" data-pantry-problem>{{ problem }}</AppAlert>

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
              @move="(stockId, locationId) => leaving(location.id, stockId, () => moveStock(stockId, locationId), `Moved ${nameOf(stockId)} to ${locations.find((l) => l.id === locationId)?.name}.`)"
              @remove="(stockId) => leaving(location.id, stockId, () => removeStock(stockId), `Removed ${nameOf(stockId)} from ${location.name}.`)"
            />
          </div>
        </div>

        <p role="status" class="sr-only" data-pantry-announce>{{ announcement }}</p>
        <AppDialog v-model:open="addingLocation" title="Add a location">
          <div class="space-y-3">
            <PantryAddLocationForm :working="working" :offline="!online" @add="(name, done) => newLocation(name, done)" />
            <AppAlert v-if="problem" data-pantry-problem>{{ problem }}</AppAlert>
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
