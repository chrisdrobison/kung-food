<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import type { PantryAmount, PantryStockDetail, StockState } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppStateButton from '@/ui/AppStateButton.vue'
import { getTodayDate } from '@/features/planning/weekDates'
import PantryFoodSearch from './PantryFoodSearch.vue'
import { toAmountDraft, amountHelp, formatAmountText, parseAmount, unitChoices } from './pantryAmount'
import { formatUseByWords } from './pantryUseBy'

const props = defineProps<{
  stock: PantryStockDetail
  locationName: string
  /** The locations that do not hold this food. */
  moveTargets: { id: string; name: string }[]
  /** Items are off while a change is on its way or the connection is down; the buttons stay on while one is on its way. */
  locked: boolean
  offline: boolean
}>()
const emit = defineEmits<{ state: [state: StockState]; amount: [amount: PantryAmount | null]; useBy: [useBy: string | null]; move: [locationId: string]; link: [foodId: string, settled: (linked: boolean) => void]; remove: [] }>()

const states: { state: StockState; tone: 'neutral' | 'caution' | 'bad' }[] = [
  { state: 'Have', tone: 'neutral' },
  { state: 'Low', tone: 'caution' },
  { state: 'Out', tone: 'bad' },
]

const shown = computed(() => formatAmountText(props.stock.amount))
const tone = computed(() => states.find((entry) => entry.state === props.stock.state)?.tone ?? 'neutral')
const editing = ref(false)
const editingUseBy = ref(false)
const useByText = ref('')
const useByTones = { bad: 'text-tone-bad-ink', caution: 'text-tone-caution-ink', muted: 'text-ink-muted' }
const useBy = computed(() => formatUseByWords(props.stock.useBy, getTodayDate()))
const text = ref('')
const unit = ref('')
const unreadable = ref(false)
const row = ref<HTMLElement | null>(null)
const linking = ref(false)
// The dialog stays once opened: a linked row is no longer an own item, and the dialog must still close and give focus back.
const linkOffered = ref(false)

let linkPending = false

function chooseFood(foodId: string) {
  if (linkPending || props.locked) return
  linkPending = true
  emit('link', foodId, (linked) => {
    linkPending = false
    if (linked) linking.value = false
  })
}

const stateItems = computed<MenuItem[]>(() =>
  states.map(({ state }) => ({
    label: state,
    checked: props.stock.state === state,
    disabled: props.locked,
    onSelect: () => emit('state', state),
  })),
)

const items = computed((): MenuItem[] => [
  ...(props.stock.foodId ? [] : [{ label: 'Choose a food', disabled: props.locked, data: { 'data-pantry-link': '' }, onSelect: openLinking }]),
  { label: shown.value ? 'Change amount' : 'Set amount', disabled: props.locked, data: { 'data-pantry-amount-edit': '' }, onSelect: edit },
  ...(props.stock.state === 'Out'
    ? []
    : [{ label: props.stock.useBy ? 'Change use-by date' : 'Set use-by date', disabled: props.locked, data: { 'data-pantry-use-by-edit': '' }, onSelect: editUseBy }]),
  ...props.moveTargets.map((target) => ({
    label: `Move to ${target.name}`,
    disabled: props.locked,
    data: { 'data-pantry-move': '', 'data-location-id': target.id },
    onSelect: () => emit('move', target.id),
  })),
  { label: `Remove from ${props.locationName}`, danger: true, disabled: props.locked, data: { 'data-pantry-remove': '' }, onSelect: () => emit('remove') },
])

function openLinking() {
  linkOffered.value = true
  linking.value = true
}

const findMenuTrigger = () => row.value?.querySelector<HTMLElement>('[data-pantry-menu]')

async function edit() {
  const draft = toAmountDraft(props.stock.amount)
  text.value = draft.text
  unit.value = draft.unit
  unreadable.value = false
  editingUseBy.value = false
  editing.value = true
  await nextTick()
  row.value?.querySelector<HTMLInputElement>('input[name="pantry-amount"]')?.focus()
}

async function editUseBy() {
  useByText.value = props.stock.useBy ?? ''
  editing.value = false
  editingUseBy.value = true
  await nextTick()
  row.value?.querySelector<HTMLInputElement>('input[name="pantry-use-by"]')?.focus()
}

function saveUseBy() {
  emit('useBy', useByText.value || null)
  close()
}

function clearUseBy() {
  emit('useBy', null)
  close()
}

function save() {
  const amount = parseAmount(text.value, unit.value)
  unreadable.value = amount === null
  if (!amount) return
  emit('amount', amount)
  close()
}

function clear() {
  emit('amount', null)
  close()
}

function close() {
  editing.value = false
  editingUseBy.value = false
  findMenuTrigger()?.focus()
}
</script>

<template>
  <li ref="row" data-pantry-stock :data-stock-id="stock.id" :data-food-id="stock.foodId ?? undefined" :data-own-item="stock.foodId ? undefined : ''" :data-state="stock.state">
    <div class="flex min-h-(--kf-row) items-center gap-2">
      <div class="min-w-0 flex-1">
        <span class="block text-sm [overflow-wrap:anywhere] pointer-coarse:text-base" data-pantry-stock-name>{{ stock.name }}</span>
        <span v-if="useBy" :class="['block text-xs pointer-coarse:text-sm', useByTones[useBy.tone]]" data-pantry-use-by>{{ useBy.text }}</span>
      </div>
      <span v-if="shown" class="shrink-0 text-sm font-medium tabular-nums" data-pantry-amount>{{ shown }}</span>
      <AppMenu :label="`${stock.name}: ${stock.state}`" :items="stateItems">
        <template #trigger>
          <AppStateButton :label="stock.state" :name="`${stock.name}: ${stock.state}`" :tone="tone" :disabled="offline" data-pantry-state />
        </template>
      </AppMenu>
      <AppMenu :label="`More for ${stock.name}`" :items="items">
        <template #trigger><AppIconButton icon="lucide:ellipsis" :label="`More for ${stock.name}`" :disabled="offline" data-pantry-menu /></template>
      </AppMenu>
    </div>
    <form v-if="editing" class="space-y-2 pb-2" novalidate data-pantry-amount-form @submit.prevent="save">
      <div class="flex items-start gap-2">
        <div class="min-w-0 flex-1">
          <AppField v-model="text" :label="`Amount of ${stock.name}`" name="pantry-amount" inputmode="decimal" autocomplete="off" />
        </div>
        <div class="w-36 shrink-0">
          <AppSelect v-model="unit" :label="`Unit of ${stock.name}`" name="pantry-unit" :options="unitChoices" />
        </div>
      </div>
      <p v-if="unreadable" class="text-error" role="alert" data-pantry-amount-problem>{{ amountHelp }}</p>
      <div class="flex flex-wrap gap-2">
        <AppButton type="submit" label="Save" :disabled="locked" data-pantry-amount-save />
        <AppButton v-if="stock.amount" variant="secondary" label="Clear" :disabled="locked" data-pantry-amount-clear @click="clear" />
        <AppButton variant="quiet" label="Cancel" @click="close" />
      </div>
    </form>
    <form v-if="editingUseBy" class="space-y-2 pb-2" novalidate data-pantry-use-by-form @submit.prevent="saveUseBy">
      <AppField v-model="useByText" :label="`Use-by date of ${stock.name}`" type="date" min="2000-01-01" max="2100-12-31" name="pantry-use-by" />
      <div class="flex flex-wrap gap-2">
        <AppButton type="submit" label="Save" :disabled="locked" data-pantry-use-by-save />
        <AppButton v-if="stock.useBy" variant="secondary" label="Clear" :disabled="locked" data-pantry-use-by-clear @click="clearUseBy" />
        <AppButton variant="quiet" label="Cancel" @click="close" />
      </div>
    </form>
    <AppDialog v-if="linkOffered" v-model:open="linking" :title="`Food for “${stock.name}”`" :focus-after-close="findMenuTrigger">
      <PantryFoodSearch
        label="Food"
        action="Use"
        :action-for="(food) => `Use ${food} for ${stock.name}`"
        :held="[]"
        :start="stock.name"
        @choose="(food) => chooseFood(food.id!)"
      />
      <template #actions>
        <AppButton variant="secondary" label="Cancel" @click="linking = false" />
      </template>
    </AppDialog>
  </li>
</template>
