<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { Ratio } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import type { Ingredient } from './recipeView'
import { anchorResult, unitChoices } from './scaleFromIngredient'
import { factorWords, multiplierWords } from './servings'

const props = defineProps<{ lines: Ingredient[]; portal?: string }>()
const emit = defineEmits<{ scale: [factor: Ratio] }>()
const open = defineModel<boolean>('open', { default: false })

const lineId = ref('')
const amount = ref('')
const unit = ref('')

const line = computed(() => props.lines.find((candidate) => candidate.id === lineId.value) ?? props.lines[0])
const lineOptions = computed(() => props.lines.map((candidate) => ({ label: candidate.text, value: candidate.id })))
const units = computed(() => (line.value?.quantity ? unitChoices(line.value.quantity) : []))
const result = computed(() => (line.value?.quantity ? anchorResult(line.value.quantity, amount.value, unit.value) : ({ kind: 'idle' } as const)))
const error = computed(() => {
  if (result.value.kind === 'invalid') return 'Enter an amount above zero, such as 2.3 or 1 1/2.'
  if (result.value.kind === 'outOfRange') return 'That is more than 100 times the recipe, or less than a hundredth of it.'
  return undefined
})
const offer = computed(() => (result.value.kind === 'ready' ? result.value.offer : null))

watch(
  open,
  (now) => {
    if (!now) return
    lineId.value = props.lines[0]?.id ?? ''
    amount.value = ''
  },
  { immediate: true },
)

watch(
  line,
  (now) => {
    unit.value = now?.quantity?.unit?.code ?? ''
  },
  { immediate: true },
)

function apply(factor: Ratio) {
  emit('scale', factor)
  open.value = false
}

function submit() {
  if (result.value.kind === 'ready') apply(result.value.factor)
}
</script>

<template>
  <AppDialog v-model:open="open" title="Scale from what you have" :portal="portal">
    <form id="scale-from-ingredient-form" class="grid gap-4" data-scale-from-form novalidate @submit.prevent="submit">
      <AppSelect v-model="lineId" label="Ingredient" name="ingredient" :options="lineOptions" data-scale-from-line />
      <AppField v-model="amount" label="Amount you have" name="amount" :error="error" autocomplete="off" inputmode="decimal" data-scale-from-amount />
      <AppSelect v-if="units.length" v-model="unit" label="Unit" name="unit" :options="units" data-scale-from-unit />
      <p v-if="result.kind === 'ready'" aria-live="polite" data-scale-from-says>Scales the recipe by {{ factorWords(result.factor) }}.</p>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <template v-if="offer">
        <AppButton variant="secondary" :label="`Round to ${multiplierWords(offer)}`" data-scale-from-round @click="apply(offer)" />
        <AppButton type="submit" form="scale-from-ingredient-form" label="Scale exactly" data-scale-from-confirm />
      </template>
      <AppButton v-else type="submit" form="scale-from-ingredient-form" label="Scale" :disabled="result.kind !== 'ready'" data-scale-from-confirm />
    </template>
  </AppDialog>
</template>
