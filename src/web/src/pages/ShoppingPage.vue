<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { UnitSystem } from '@/kitchen'
import { useOnline } from '@/features/export/useOnline'
import { useLiveStore } from '@/features/live/useLiveStore'
import { weightNote } from '@/features/recipe/recipeModel'
import { formatAisleTitle } from '@/features/shopping/shoppingAmount'
import { needsConnection } from '@/features/shopping/shoppingSource'
import ShoppingItemRow from '@/features/shopping/ShoppingItemRow.vue'
import PutInPantrySheet from '@/features/shopping/PutInPantrySheet.vue'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'

const KEY = 'kf-shopping-units'
const online = useOnline()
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
  removeItem,
  removeRecipe,
  clearChecked,
} = useShoppingList()
useErrorToast(() => (status.value === 'ready' ? problem.value : null))
const live = useLiveStore()
let unfollow: (() => void) | null = null

const readRestoredUnitSystem = (): UnitSystem => {
  try {
    return localStorage.getItem(KEY) === 'metric' ? 'metric' : 'us'
  } catch {
    return 'us'
  }
}
const system = ref<UnitSystem>(readRestoredUnitSystem())
watch(system, (value) => {
  try {
    localStorage.setItem(KEY, value)
  } catch {
    // The choice then lasts only until the page closes.
  }
})

const text = ref('')
const working = ref(false)
const page = ref<HTMLElement | null>(null)

const lastInStep = computed(() =>
  syncedAt.value ? new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(syncedAt.value)) : null,
)

const items = computed(() => (list.value?.aisles ?? []).flatMap((aisle) => aisle.items))
const checkedCount = computed(() => items.value.filter((item) => item.checked).length)
const checkedFoods = computed(() => {
  const seen = new Map<string, { id: string; name: string }>()
  for (const item of items.value) if (item.checked && item.foodId && !seen.has(item.foodId)) seen.set(item.foodId, { id: item.foodId, name: item.text })
  return [...seen.values()]
})
const checkedNotFoods = computed(() => items.value.filter((item) => item.checked && !item.foodId).length)
const putting = ref(false)
const toast = useAppToast()
const hasEstimate = computed(() => items.value.some((item) => item.amount.estimate))

const listMenu = computed((): MenuItem[] => [
  {
    label: system.value === 'us' ? 'Show metric units' : 'Show US units',
    onSelect: () => (system.value = system.value === 'us' ? 'metric' : 'us'),
  },
  ...(checkedFoods.value.length > 0
    ? [{ label: 'Put checked in pantry', disabled: working.value || !online.value, data: { 'data-shopping-put-in-pantry': '' }, onSelect: () => (putting.value = true) }]
    : []),
  ...(checkedCount.value > 0
    ? [{ label: 'Clear checked', disabled: working.value || !online.value, data: { 'data-shopping-clear': '' }, onSelect: () => void run(clearChecked) }]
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

async function add() {
  if (!text.value.trim()) return
  if (await run(() => addByHand(text.value))) text.value = ''
}

const findRowMenus = () => [...(page.value?.querySelectorAll<HTMLElement>('[data-shopping-item] [data-shopping-menu]') ?? [])]

/** Removes a row and focuses the next row's menu, else the previous, else the add field. */
async function removeRowAndMoveFocus(itemId: string, action: () => Promise<boolean>) {
  const at = items.value.findIndex((item) => item.id === itemId)
  const done = await run(action)
  if (!done) return
  await nextTick()
  if (document.activeElement && document.activeElement !== document.body && page.value?.contains(document.activeElement)) return
  const left = findRowMenus()
  const next = left.length > 0 ? left[Math.min(at, left.length - 1)] : page.value?.querySelector<HTMLElement>('input[name="shopping-item"]')
  next?.focus()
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
  <div ref="page" class="p-4 md:p-6" data-shopping-page>
    <template v-if="!online && status !== 'ready'">
      <h1 class="text-2xl font-semibold">Shopping</h1>
      <p class="mt-4 text-ink-muted" data-shopping-offline>{{ needsConnection }}</p>
    </template>

    <template v-else-if="status === 'ready'">
      <header class="flex flex-wrap items-center gap-x-3 gap-y-2">
        <h1 class="text-2xl font-semibold">Shopping</h1>
        <p v-if="items.length > 0" class="text-ink-muted" data-shopping-count>{{ checkedCount }} of {{ items.length }} checked</p>
        <AppInfo v-if="hasEstimate" label="About estimated weights"><p data-weight-note>{{ weightNote }}</p></AppInfo>
        <form class="order-last flex w-full items-center gap-2 lg:order-none lg:ml-auto lg:w-auto lg:min-w-96 lg:flex-1 lg:max-w-lg" novalidate @submit.prevent="add">
          <div class="min-w-0 flex-1">
            <AppField v-model="text" label="Add an item" hide-label placeholder="Add an item" name="shopping-item" autocomplete="off" data-shopping-add />
          </div>
          <AppButton type="submit" label="Add" :loading="working" data-shopping-add-submit />
        </form>
        <AppMenu v-if="items.length > 0" label="More for the shopping list" :items="listMenu" class="ml-auto lg:ml-0" />
      </header>

      <div class="mt-4 space-y-4">
        <p v-if="!online" class="text-ink-muted" data-shopping-offline data-shopping-device-copy>
          Offline, last in step {{ lastInStep }}; recipe changes, Put in pantry and Clear checked need a connection.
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
        <AppAlert v-if="dropped.length > 0" title="Some changes were not sent" data-shopping-dropped>
          <ul class="list-disc pl-5">
            <li v-for="(change, index) in dropped" :key="index" data-shopping-dropped-change>{{ change.label }}: {{ change.reason }}</li>
          </ul>
          <AppButton variant="quiet" label="Dismiss" data-shopping-dropped-dismiss @click="forgetDropped" />
        </AppAlert>

        <div v-if="items.length > 0" class="-mx-1 gap-x-10 lg:columns-2 2xl:columns-3">
          <section v-for="aisle in list!.aisles" :key="aisle.aisle ?? 'other'" class="mb-4 break-inside-avoid px-1" data-shopping-aisle :data-aisle="aisle.aisle ?? 'Other'">
            <h2 class="font-semibold">{{ formatAisleTitle(aisle.aisle) }}</h2>
            <ul class="divide-y divide-line">
              <ShoppingItemRow
                v-for="item in aisle.items"
                :key="item.id"
                :item="item"
                :system="system"
                :busy="working"
                :offline="!online"
                @check="(checked) => run(() => setChecked(item.id, checked))"
                @delete="removeRowAndMoveFocus(item.id, () => removeItem(item.id))"
                @remove-recipe="(recipeId) => removeRowAndMoveFocus(item.id, () => removeRecipe(recipeId))"
              />
            </ul>
          </section>
        </div>
      </div>
    </template>

    <template v-else>
      <h1 class="text-2xl font-semibold">Shopping</h1>
      <p v-if="status === 'loading' || status === 'idle'" class="mt-4 text-ink-muted">Loading the shopping list…</p>
      <div v-else class="mt-4 space-y-3 sm:max-w-xl">
        <AppAlert title="Could not load the shopping list" data-shopping-failed>{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>
    </template>
    <PutInPantrySheet v-model:open="putting" :foods="checkedFoods" :not-foods="checkedNotFoods" @done="(count) => toast.say(`Put ${count === 1 ? '1 food' : `${count} foods`} in the pantry.`)" />
  </div>
</template>
