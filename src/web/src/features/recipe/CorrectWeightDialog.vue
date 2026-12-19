<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { basisFood, gramsInput } from './correctWeight'
import { removeFoodWeight, saveFoodWeight } from './foodWeightSource'
import { failureOf } from './recipeSource'
import type { Ingredient } from './recipeView'

const props = defineProps<{ ingredient: Ingredient | null }>()
const emit = defineEmits<{ changed: [] }>()
const open = defineModel<boolean>('open', { default: false })

const basis = computed(() => props.ingredient?.weight?.basis)
const food = computed(() => props.ingredient?.knownFood)
const label = computed(() => (basis.value && food.value ? `${basisFood(basis.value, food.value.name)} weighs` : ''))
const household = computed(() => props.ingredient?.weight?.source === 'household')

const grams = ref('')
const working = ref(false)
const problem = ref('')

watch(
  open,
  (now) => {
    if (!now || !basis.value) return
    grams.value = gramsInput(basis.value.grams)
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
    problem.value = failureOf(error).message
  } finally {
    working.value = false
  }
}

const save = () => change(() => saveFoodWeight(food.value!.id, basis.value!.measure, basis.value!.preparation, grams.value.trim()))
const useUsda = () => change(() => removeFoodWeight(food.value!.id, basis.value!.measure, basis.value!.preparation))
</script>

<template>
  <AppDialog v-model:open="open" title="Correct weight">
    <form id="correct-weight-form" class="grid gap-3" data-correct-weight-form novalidate @submit.prevent="save">
      <AppField v-model="grams" :label="label" name="grams" suffix="g" inputmode="decimal" autocomplete="off" data-correct-weight-grams />
      <p class="text-sm text-ink-muted">Your household's weight replaces USDA's in every recipe.</p>
      <AppAlert v-if="problem" data-correct-weight-problem>{{ problem }}</AppAlert>
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <AppButton v-if="household" variant="secondary" label="Use USDA's weight" :disabled="working" data-correct-weight-usda @click="useUsda" />
      <AppButton type="submit" form="correct-weight-form" label="Save" :disabled="working || grams.trim() === ''" data-correct-weight-save />
    </template>
  </AppDialog>
</template>
