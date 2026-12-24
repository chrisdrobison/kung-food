<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppInfo from '@/ui/AppInfo.vue'
import IngredientAmount from '../IngredientAmount.vue'
import { describeShownIngredient, formatIngredientLabel, weightNote, type Ingredient, type IngredientGroup, type UnitView, type WeightUnit } from '../recipeModel'
import type { Rational } from '@/kitchen'

const props = defineProps<{
  groups: IngredientGroup[]
  factor: Rational
  units: UnitView
  weightUnit: WeightUnit
  ticked: ReadonlySet<string>
  /** The lines of the step on screen, which stand out from the rest. */
  inStep?: ReadonlySet<string>
}>()
const emit = defineEmits<{ toggle: [id: string, on: boolean] }>()

const describeLine = (ingredient: Ingredient) => describeShownIngredient(ingredient, props.factor, props.units, props.weightUnit)
const hasEstimate = computed(() => props.groups.some((group) => group.ingredients.some((ingredient) => describeLine(ingredient).estimate)))
const isMuted = (id: string) => props.ticked.has(id) || (!!props.inStep?.size && !props.inStep.has(id))

const root = ref<HTMLElement | null>(null)
watch(
  () => [...(props.inStep ?? [])].join(),
  async () => {
    await nextTick()
    root.value?.querySelector('[data-in-step]')?.scrollIntoView?.({ block: 'nearest' })
  },
  { immediate: true },
)
</script>

<template>
  <div ref="root">
    <section v-for="group in groups" :key="group.id" :role="group.title ? 'group' : undefined" :aria-label="group.title || undefined" class="mb-3 last:mb-0">
      <h3 v-if="group.title" class="mb-1 font-semibold">{{ group.title }}</h3>
      <ul class="space-y-0.5">
        <li
          v-for="ingredient in group.ingredients"
          :key="ingredient.id"
          class="relative -mx-2.5 flex min-h-12 items-center rounded-[0.625rem] px-2.5 py-1 [&>div]:w-full"
          :class="inStep?.has(ingredient.id) && 'bg-sunken'"
          data-cook-ingredient
          :data-in-step="inStep?.has(ingredient.id) ? '' : undefined"
        >
          <AppCheckbox stretch :model-value="ticked.has(ingredient.id)" :label="formatIngredientLabel(ingredient)" @update:model-value="emit('toggle', ingredient.id, $event === true)">
            <template #label>
              <span class="flex items-center gap-3 leading-snug" :class="[isMuted(ingredient.id) && 'text-ink-muted', ticked.has(ingredient.id) && 'line-through']">
                <span class="w-21 shrink-0 font-bold" data-amount><IngredientAmount :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" /></span>{{ ' ' }}<span class="min-w-0 [overflow-wrap:anywhere]">{{ formatIngredientLabel(ingredient) }}<span v-if="describeLine(ingredient).tasteAdjust" data-taste-adjust class="text-sm text-ink-muted">, taste and adjust</span><span v-if="describeLine(ingredient).notScaled" data-not-scaled class="text-sm text-ink-muted">, not scaled</span></span>
              </span>
            </template>
          </AppCheckbox>
        </li>
      </ul>
    </section>
    <div v-if="hasEstimate" class="flex justify-end">
      <AppInfo label="About estimated weights" portal="#kf-night"><p data-weight-note>{{ weightNote }}</p></AppInfo>
    </div>
  </div>
</template>
