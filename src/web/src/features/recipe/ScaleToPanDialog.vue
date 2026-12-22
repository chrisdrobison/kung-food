<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { Rational } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { describePan, readPan } from './panReader'
import { computePanResult } from './scaleToPan'
import { formatFactor, formatMultiplier } from './servings'

const props = defineProps<{ recipePan: string; portal?: string }>()
const emit = defineEmits<{ scale: [factor: Rational] }>()
const open = defineModel<boolean>('open', { default: false })

const recipeText = ref('')
const yoursText = ref('')

const BAD_PAN = 'Write a pan as 9x13, 8 in square or 23 cm round.'
const result = computed(() => computePanResult(recipeText.value, yoursText.value))
const describe = (text: string) => {
  const pan = readPan(text)
  return pan ? describePan(pan) : undefined
}
const isUnreadable = (text: string) => text.trim() !== '' && !readPan(text)
const recipeError = computed(() => (isUnreadable(recipeText.value) || (recipeText.value.trim() === '' && yoursText.value.trim() !== '') ? BAD_PAN : undefined))
const yoursError = computed(() => (isUnreadable(yoursText.value) ? BAD_PAN : undefined))
const rangeError = computed(() => (result.value.kind === 'outOfRange' ? 'That is more than 100 times the recipe, or less than a hundredth of it.' : undefined))
const offer = computed(() => (result.value.kind === 'ready' ? result.value.offer : null))

watch(
  open,
  (now) => {
    if (!now) return
    recipeText.value = props.recipePan
    yoursText.value = ''
  },
  { immediate: true },
)

function apply(factor: Rational) {
  emit('scale', factor)
  open.value = false
}

function submit() {
  if (result.value.kind === 'ready') apply(result.value.factor)
}
</script>

<template>
  <AppDialog v-model:open="open" title="Scale to your pan" :portal="portal">
    <form id="scale-to-pan-form" class="grid gap-4" data-scale-to-pan-form novalidate @submit.prevent="submit">
      <AppField v-model="recipeText" label="Recipe's pan" name="recipe-pan" :hint="describe(recipeText)" :error="recipeError" autocomplete="off" data-scale-to-pan-recipe />
      <AppField v-model="yoursText" label="Your pan" name="your-pan" :hint="describe(yoursText)" :error="yoursError ?? rangeError" autocomplete="off" data-scale-to-pan-yours />
      <p v-if="result.kind === 'ready'" aria-live="polite" data-scale-to-pan-says>Scales the recipe by {{ formatFactor(result.factor) }}. Keep the oven temperature and check doneness early.</p>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <template v-if="offer">
        <AppButton variant="secondary" :label="`Round to ${formatMultiplier(offer)}`" data-scale-to-pan-round @click="apply(offer)" />
        <AppButton type="submit" form="scale-to-pan-form" label="Scale exactly" data-scale-to-pan-confirm />
      </template>
      <AppButton v-else type="submit" form="scale-to-pan-form" label="Scale" :disabled="result.kind !== 'ready'" data-scale-to-pan-confirm />
    </template>
  </AppDialog>
</template>
