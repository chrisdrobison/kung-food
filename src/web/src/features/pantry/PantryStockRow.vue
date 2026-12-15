<script setup lang="ts">
import { computed, ref } from 'vue'
import type { PantryAmount, PantryStockDetail, StockState } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { amountDraft, amountHelp, amountText, parseAmount, unitChoices } from './pantryAmount'

const props = defineProps<{ stock: PantryStockDetail; locked: boolean }>()
const emit = defineEmits<{ state: [state: StockState]; amount: [amount: PantryAmount | null]; remove: [] }>()

const stateChoices = [
  { label: 'Have', value: 'Have' },
  { label: 'Low', value: 'Low' },
  { label: 'Out', value: 'Out' },
]

const shown = computed(() => amountText(props.stock.amount))
const editing = ref(false)
const text = ref('')
const unit = ref('')
const unreadable = ref(false)

const choice = computed({
  get: () => props.stock.state as string,
  set: (value) => {
    if (value && value !== props.stock.state) emit('state', value as StockState)
  },
})

function edit() {
  const draft = amountDraft(props.stock.amount)
  text.value = draft.text
  unit.value = draft.unit
  unreadable.value = false
  editing.value = true
}

function save() {
  const amount = parseAmount(text.value, unit.value)
  unreadable.value = amount === null
  if (!amount) return
  emit('amount', amount)
  editing.value = false
}

function clear() {
  emit('amount', null)
  editing.value = false
}
</script>

<template>
  <li class="space-y-2 py-3" data-pantry-stock :data-stock-id="stock.id" :data-food-id="stock.foodId" :data-state="stock.state">
    <div class="flex items-center justify-between gap-2">
      <span class="min-w-0 break-words font-medium" data-pantry-stock-name>{{ stock.name }}</span>
      <AppButton
        variant="quiet"
        label="Remove"
        :aria-label="`Remove ${stock.name}`"
        :disabled="locked"
        data-pantry-remove
        @click="emit('remove')"
      />
    </div>
    <AppSegmentedControl v-model="choice" :label="`State of ${stock.name}`" :options="stateChoices" :class="locked ? 'pointer-events-none opacity-60' : ''" />
    <div v-if="!editing" class="flex flex-wrap items-center gap-2">
      <span v-if="shown" class="font-medium tabular-nums" data-pantry-amount>{{ shown }}</span>
      <AppButton
        variant="quiet"
        :label="shown ? 'Change amount' : 'Set amount'"
        :aria-label="`${shown ? 'Change' : 'Set'} the amount of ${stock.name}`"
        :disabled="locked"
        data-pantry-amount-edit
        @click="edit"
      />
    </div>
    <form v-else class="space-y-2" novalidate data-pantry-amount-form @submit.prevent="save">
      <div class="flex items-start gap-2">
        <div class="min-w-0 flex-1">
          <AppField
            v-model="text"
            :label="`Amount of ${stock.name}`"
            name="pantry-amount"
            inputmode="decimal"
            autocomplete="off"
            compact
          />
        </div>
        <div class="w-36 shrink-0">
          <AppSelect v-model="unit" :label="`Unit of ${stock.name}`" name="pantry-unit" :options="unitChoices" />
        </div>
      </div>
      <p v-if="unreadable" class="text-error" role="alert" data-pantry-amount-problem>{{ amountHelp }}</p>
      <div class="flex flex-wrap gap-2">
        <AppButton type="submit" label="Save" :disabled="locked" data-pantry-amount-save />
        <AppButton v-if="stock.amount" variant="secondary" label="Clear" :disabled="locked" data-pantry-amount-clear @click="clear" />
        <AppButton variant="quiet" label="Cancel" @click="editing = false" />
      </div>
    </form>
  </li>
</template>
