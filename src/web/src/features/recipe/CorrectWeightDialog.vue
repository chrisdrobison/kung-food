<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { formatBasisFood, formatGramsInput } from './correctWeight'
import { removeFoodWeight, saveFoodWeight } from './foodWeightSource'
import { toFailure } from './recipeSource'
import type { Ingredient } from './recipeModel'

const props = defineProps<{ ingredient: Ingredient | null }>()
const emit = defineEmits<{ changed: [] }>()
const open = defineModel<boolean>('open', { default: false })

const basis = computed(() => props.ingredient?.weight?.basis)
const food = computed(() => props.ingredient?.knownFood)
const label = computed(() => (basis.value && food.value ? `${formatBasisFood(basis.value, food.value.name)} weighs` : ''))
const household = computed(() => props.ingredient?.weight?.source === 'household')

const grams = ref('')
const working = ref(false)
const problem = ref('')
useErrorToast(problem)

watch(
  open,
  (now) => {
    if (!now || !basis.value) return
    grams.value = formatGramsInput(basis.value.grams)
    problem.value = ''
  },
  { immediate: true },
)

async function change(apply: () => Promise<void>) {
  if (working.value || !basis.value || !food.value) return
  working.value = true
  problem.value = ''
  try {
    await apply()
    open.value = false
    emit('changed')
  } catch (error) {
    problem.value = toFailure(error).message
  } finally {
    working.value = false
  }
}

const save = () => change(() => saveFoodWeight(food.value!.id, basis.value!.measure, basis.value!.preparation, grams.value.trim()))
const restoreUsdaWeight = () => change(() => removeFoodWeight(food.value!.id, basis.value!.measure, basis.value!.preparation))
</script>

<template>
  <AppDialog v-model:open="open" title="Correct weight">
    <form id="correct-weight-form" class="grid gap-3" data-correct-weight-form novalidate @submit.prevent="save">
      <AppField v-model="grams" :label="label" name="grams" suffix="g" inputmode="decimal" autocomplete="off" data-correct-weight-grams />
      <p class="text-sm text-ink-muted">Your household's weight replaces USDA's in every recipe.</p>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <AppButton v-if="household" variant="secondary" label="Use USDA's weight" :disabled="working" data-correct-weight-usda @click="restoreUsdaWeight" />
      <AppButton type="submit" form="correct-weight-form" label="Save" :disabled="working || grams.trim() === ''" data-correct-weight-save />
    </template>
  </AppDialog>
</template>
