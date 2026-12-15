<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import { useLiveStore } from '@/features/live/useLiveStore'
import { modelIsAvailable } from '@/features/models/modelUsageSource'
import PantryLocationSection from '@/features/pantry/PantryLocationSection.vue'
import PantryLocationsDialog from '@/features/pantry/PantryLocationsDialog.vue'
import PantryPhotoSheet from '@/features/pantry/PantryPhotoSheet.vue'
import { needsConnection } from '@/features/pantry/pantrySource'
import { usePantry } from '@/features/pantry/usePantry'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'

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
  removeStock,
} = usePantry()
const live = useLiveStore()
let unfollow: (() => void) | null = null

const name = ref('')
const working = ref(false)
const managing = ref(false)
const photographing = ref(false)
const modelOffered = ref(false)

const locations = computed(() => pantry.value?.locations ?? [])
const locked = computed(() => working.value || !online.value)

async function run(action: () => Promise<boolean>) {
  working.value = true
  try {
    return await action()
  } finally {
    working.value = false
  }
}

async function add() {
  if (!name.value.trim()) return
  if (await run(() => addLocation(name.value))) name.value = ''
}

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
  <div class="p-4 md:p-6" data-pantry-page>
    <h1 class="text-2xl font-semibold">Pantry</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />

    <p v-if="!online && status !== 'ready'" class="mt-4 text-ink-muted" data-pantry-offline>{{ needsConnection }}</p>

    <template v-else>
      <p v-if="status === 'loading' || status === 'idle'" class="mt-4 text-ink-muted">Loading the pantry…</p>

      <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
        <AppAlert title="Could not load the pantry" data-pantry-failed>{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>

      <div v-else class="mt-4 space-y-4 sm:max-w-xl">
        <p v-if="!online" class="text-ink-muted" data-pantry-offline>{{ needsConnection }}</p>
        <p v-else-if="live.late" class="flex items-center gap-3 text-ink-muted" data-pantry-live-down>
          Changes from others may be late.
          <AppButton variant="quiet" label="Refresh" data-pantry-refresh @click="refresh" />
        </p>
        <AppAlert v-if="problem" data-pantry-problem>{{ problem }}</AppAlert>

        <p v-if="locations.length === 0" class="text-ink-muted" data-pantry-no-locations>
          Add a location, such as Freezer, to say what you keep in it.
        </p>
        <template v-else>
          <div class="flex justify-end gap-2">
            <AppButton
              v-if="modelOffered"
              variant="secondary"
              label="Add from a photo"
              :disabled="!online"
              data-pantry-photo
              @click="photographing = true"
            />
            <AppButton variant="secondary" label="Manage locations" data-pantry-manage @click="managing = true" />
          </div>
          <div class="space-y-6">
            <PantryLocationSection
              v-for="location in locations"
              :key="location.id"
              :location="location"
              :locked="locked"
              @add="(food) => run(() => stockFood(location.id, food.id))"
              @state="(stockId, state) => run(() => setState(stockId, state))"
              @amount="(stockId, amount) => run(() => setAmount(stockId, amount))"
              @remove="(stockId) => run(() => removeStock(stockId))"
            />
          </div>
        </template>

        <form class="flex items-end gap-2" novalidate @submit.prevent="add">
          <div class="min-w-0 flex-1">
            <AppField v-model="name" label="New location" name="pantry-location" autocomplete="off" :disabled="!online" />
          </div>
          <AppButton type="submit" label="Add a location" :loading="working" :disabled="!online" data-pantry-add-location />
        </form>

        <PantryPhotoSheet v-model:open="photographing" :locations="locations" />
        <PantryLocationsDialog
          v-model:open="managing"
          :locations="locations"
          :locked="locked"
          @rename="(id, next) => run(() => renameLocation(id, next))"
          @move="(ids) => run(() => reorderLocations(ids))"
          @remove="(id) => run(() => removeLocation(id))"
        />
      </div>
    </template>
  </div>
</template>
