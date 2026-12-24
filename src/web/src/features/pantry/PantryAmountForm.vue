<script setup lang="ts">
import { nextTick, ref, useTemplateRef } from 'vue'
import type { PantryAmount, PantryStockDetail } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { amountHelp, formatAmountText, parseAmount, toAmountDraft, unitChoices } from './pantryAmount'

const props = defineProps<{ stock: PantryStockDetail; locked: boolean; offline: boolean }>()
const emit = defineEmits<{ save: [amount: PantryAmount | null] }>()

const root = useTemplateRef<HTMLElement>('root')
const editing = ref(false)
const text = ref('')
const unit = ref('')
const unreadable = ref(false)

async function edit() {
  const draft = toAmountDraft(props.stock.amount)
  text.value = draft.text
  unit.value = draft.unit
  unreadable.value = false
  editing.value = true
  await nextTick()
  root.value?.querySelector<HTMLInputElement>('input[name="pantry-amount"]')?.focus()
}

async function close() {
  editing.value = false
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-pantry-amount-edit]')?.focus()
}

function save() {
  const amount = parseAmount(text.value, unit.value)
  unreadable.value = amount === null
  if (!amount) return
  emit('save', amount)
  void close()
}

function clear() {
  emit('save', null)
  void close()
}
</script>

<template>
  <div ref="root">
    <AppButton v-if="!editing" variant="quiet" class="-ml-3.5 text-primary" :disabled="offline" data-pantry-amount-edit @click="edit">
      <template v-if="stock.amount"
        >Exact amount: <span class="tabular-nums" data-pantry-amount>{{ formatAmountText(stock.amount) }}</span></template
      >
      <template v-else>Add an exact amount</template>
    </AppButton>
    <form v-else class="space-y-2" novalidate data-pantry-amount-form @submit.prevent="save">
      <div class="flex items-start gap-2">
        <div class="min-w-0 flex-1">
          <AppField v-model="text" :label="`Amount of ${stock.name}`" name="pantry-amount" inputmode="decimal" autocomplete="off" :disabled="offline" />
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
  </div>
</template>
