<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { UnitSystem } from '@/kitchen'
import { useOnline } from '@/features/export/useOnline'
import { useLiveStore } from '@/features/live/useLiveStore'
import { weightNote } from '@/features/recipe/recipeView'
import { aisleTitle } from '@/features/shopping/shoppingAmount'
import { needsConnection } from '@/features/shopping/shoppingSource'
import ShoppingItemRow from '@/features/shopping/ShoppingItemRow.vue'
import PutInPantrySheet from '@/features/shopping/PutInPantrySheet.vue'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'

const KEY = 'kf-shopping-units'
const online = useOnline()
const {
  list,
  status,
  problem,
  fromDevice,
  syncedAt,
  waiting,
  sent,
  dropped,
  forgetDropped,
  load,
  follow,
  refresh,
  addByHand,
  setChecked,
  removeItem,
  removeRecipe,
  clearChecked,
} = useShoppingList()
const live = useLiveStore()
let unfollow: (() => void) | null = null

const restored = (): UnitSystem => {
  try {
    return localStorage.getItem(KEY) === 'metric' ? 'metric' : 'us'
  } catch {
    return 'us'
  }
}
const system = ref<UnitSystem>(restored())
watch(system, (value) => {
  try {
    localStorage.setItem(KEY, value)
  } catch {
    // The choice then lasts only until the page closes.
  }
})
const choice = computed({
  get: () => system.value as string,
  set: (value) => (system.value = value === 'metric' ? 'metric' : 'us'),
})
const unitChoices = [
  { label: 'US', value: 'us' },
  { label: 'Metric', value: 'metric' },
]

const text = ref('')
const working = ref(false)

const lastInStep = computed(() =>
  syncedAt.value ? new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(syncedAt.value)) : null,
)
const onlineOnlyId = 'shopping-online-only'

const items = computed(() => (list.value?.aisles ?? []).flatMap((aisle) => aisle.items))
const hasChecked = computed(() => items.value.some((item) => item.checked))
const checkedFoods = computed(() => {
  const seen = new Map<string, { id: string; name: string }>()
  for (const item of items.value) if (item.checked && item.foodId && !seen.has(item.foodId)) seen.set(item.foodId, { id: item.foodId, name: item.text })
  return [...seen.values()]
})
const checkedNotFoods = computed(() => items.value.filter((item) => item.checked && !item.foodId).length)
const putting = ref(false)
const stocked = ref<number | null>(null)
const hasEstimate = computed(() => items.value.some((item) => item.amount.estimate))

async function run(action: () => Promise<boolean>) {
  working.value = true
  try {
    return await action()
  } finally {
    working.value = false
  }
}

async function add() {
  if (!text.value.trim()) return
  if (await run(() => addByHand(text.value))) text.value = ''
}

onMounted(() => {
  unfollow = follow()
  void load()
})
onBeforeUnmount(() => unfollow?.())
watch(online, (now) => {
  if (now && status.value !== 'ready') void load()
})
</script>

<template>
  <div class="p-4 md:p-6" data-shopping-page>
    <h1 class="text-2xl font-semibold">Shopping</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />

    <p v-if="!online && status !== 'ready'" class="mt-4 text-ink-muted" data-shopping-offline>{{ needsConnection }}</p>

    <template v-else>
      <p v-if="status === 'loading' || status === 'idle'" class="mt-4 text-ink-muted">Loading the shopping list…</p>

      <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
        <AppAlert title="Could not load the shopping list" data-shopping-failed>{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>

      <div v-else class="mt-4 space-y-4 sm:max-w-xl">
        <form class="flex items-end gap-2" novalidate @submit.prevent="add">
          <div class="min-w-0 flex-1">
            <AppField v-model="text" label="Add an item" name="shopping-item" autocomplete="off" data-shopping-add />
          </div>
          <AppButton type="submit" label="Add" :loading="working" data-shopping-add-submit />
        </form>
        <AppAlert v-if="problem" data-shopping-problem>{{ problem }}</AppAlert>
        <p v-if="!online" :id="onlineOnlyId" class="text-ink-muted" data-shopping-offline data-shopping-device-copy>
          Offline, last in step {{ lastInStep }}; recipe changes and Clear checked need a connection.
        </p>
        <p v-else-if="fromDevice" class="text-ink-muted" data-shopping-device-copy>
          Could not reach Kung Food: this is this device's copy, last in step {{ lastInStep }}.
        </p>
        <p v-else-if="live.late" class="flex items-center gap-3 text-ink-muted" data-shopping-live-down>
          Changes from others may be late.
          <AppButton variant="quiet" label="Refresh" data-shopping-refresh @click="refresh" />
        </p>

        <p v-if="waiting > 0" class="text-ink-muted" data-shopping-waiting :data-count="waiting">
          {{ waiting === 1 ? '1 change is' : `${waiting} changes are` }} waiting to be sent.
        </p>
        <p v-else-if="sent" class="text-ink-muted" data-shopping-sent>Your changes were sent.</p>
        <AppAlert v-if="dropped.length > 0" title="Some changes were not sent" data-shopping-dropped>
          <ul class="list-disc pl-5">
            <li v-for="(change, index) in dropped" :key="index" data-shopping-dropped-change>{{ change.label }}: {{ change.reason }}</li>
          </ul>
          <AppButton variant="quiet" label="Dismiss" data-shopping-dropped-dismiss @click="forgetDropped" />
        </AppAlert>

        <p v-if="items.length === 0" class="text-ink-muted" data-shopping-empty>
          Your shopping list is empty.
        </p>

        <template v-else>
          <AppSegmentedControl v-model="choice" label="Units" :options="unitChoices" />
          <section v-for="aisle in list!.aisles" :key="aisle.aisle ?? 'other'" data-shopping-aisle :data-aisle="aisle.aisle ?? 'Other'">
            <h2 class="font-semibold">{{ aisleTitle(aisle.aisle) }}</h2>
            <ul class="divide-y divide-line">
              <ShoppingItemRow
                v-for="item in aisle.items"
                :key="item.id"
                :item="item"
                :system="system"
                :busy="working"
                :offline="!online"
                :note-id="onlineOnlyId"
                @check="(checked) => run(() => setChecked(item.id, checked))"
                @delete="run(() => removeItem(item.id))"
                @remove-recipe="(recipeId) => run(() => removeRecipe(recipeId))"
              />
            </ul>
          </section>
          <p v-if="hasEstimate" class="text-sm text-ink-muted" data-weight-note>{{ weightNote }}</p>
          <div v-if="hasChecked" class="flex flex-wrap gap-2">
            <AppButton
              v-if="checkedFoods.length > 0"
              variant="secondary"
              label="Put in pantry"
              :disabled="working || !online"
              :aria-describedby="online ? undefined : onlineOnlyId"
              data-shopping-put-in-pantry
              @click="putting = true"
            />
            <AppButton
              variant="secondary"
              label="Clear checked"
              :disabled="working || !online"
              :aria-describedby="online ? undefined : onlineOnlyId"
              data-shopping-clear
              @click="run(clearChecked)"
            />
          </div>
          <p v-if="stocked !== null" role="status" class="text-ink-muted" data-shopping-pantry-notice>
            Put {{ stocked === 1 ? '1 food' : `${stocked} foods` }} in the pantry.
          </p>
        </template>
      </div>
    </template>
    <PutInPantrySheet v-model:open="putting" :foods="checkedFoods" :not-foods="checkedNotFoods" @done="stocked = $event" />
  </div>
</template>
