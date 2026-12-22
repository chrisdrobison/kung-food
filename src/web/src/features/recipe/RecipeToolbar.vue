<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { equals, createRational } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import ScaleFromIngredientDialog from './ScaleFromIngredientDialog.vue'
import ScaleToPanDialog from './ScaleToPanDialog.vue'
import ServingsStepper from './ServingsStepper.vue'
import { amountViews, parseScale, scaleOptions, type UnitView, type WeightUnit } from './recipeModel'
import { formatFactor } from './servings'
import { useScaling, type Scalable } from './useScaling'

const props = defineProps<Scalable>()
const scale = defineModel<string>('scale', { required: true })
const units = defineModel<UnitView>('units', { required: true })
const weightUnit = defineModel<WeightUnit>('weightUnit', { required: true })

const { factor, servings, lines, recipePan, setFactor, setServings } = useScaling(props, scale)

const root = ref<HTMLElement | null>(null)
const fromOpen = ref(false)
const panOpen = ref(false)

const scaled = computed(() => !equals(factor.value, createRational(1n)))

const scaleItems = computed<MenuItem[]>(() => {
  const dialogs: MenuItem[] = []
  if (lines.value.length > 0) dialogs.push({ label: 'Scale from what you have', data: { 'data-scale-from': '' }, onSelect: () => (fromOpen.value = true) })
  if (recipePan.value) dialogs.push({ label: 'Scale to your pan', data: { 'data-scale-to-pan': '' }, onSelect: () => (panOpen.value = true) })
  return [
    ...scaleOptions.map(({ label, value }) => ({ label, checked: equals(parseScale(value), factor.value), onSelect: () => (scale.value = value) })),
    ...dialogs.map((item, at) => ({ ...item, startsGroup: at === 0 })),
  ]
})

const view = computed(() => amountViews.find((option) => option.units === units.value && (option.units !== 'weight' || option.weightUnit === weightUnit.value))!)
const unitItems = computed<MenuItem[]>(() =>
  amountViews.map((option) => ({
    label: option.label,
    checked: option === view.value,
    onSelect: () => {
      units.value = option.units
      if (option.weightUnit) weightUnit.value = option.weightUnit
    },
  })),
)

async function reset() {
  scale.value = '1'
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-scale-menu]')?.focus()
}
</script>

<template>
  <div ref="root" class="@container max-w-md" data-recipe-toolbar>
    <div class="flex items-center gap-2">
      <ServingsStepper v-if="recipeYield && servings" class="min-w-0 flex-1" :recipe-yield="recipeYield" :servings="servings" @set="setServings" />
      <AppMenu v-else label="Scale" :items="scaleItems">
        <template #trigger>
          <AppButton variant="secondary" data-scale-menu>Scale<AppIcon name="lucide:chevron-down" class="size-4" aria-hidden="true" /></AppButton>
        </template>
      </AppMenu>
      <AppMenu label="Units" :items="unitItems">
        <template #trigger>
          <AppButton variant="secondary" :aria-label="`Units: ${view.label}`" data-units-menu>{{ view.label }}<AppIcon name="lucide:chevron-down" class="size-4" aria-hidden="true" /></AppButton>
        </template>
      </AppMenu>
      <AppMenu v-if="servings" label="More ways to scale" :items="scaleItems">
        <template #trigger><AppIconButton icon="lucide:ellipsis" label="More ways to scale" variant="secondary" full data-scale-menu /></template>
      </AppMenu>
    </div>
    <p v-if="scaled" class="mt-1 flex items-center gap-1 text-sm text-ink-muted" data-scale-words>
      <span><span class="sr-only">Scaled by </span>{{ formatFactor(factor) }}</span>
      <span aria-hidden="true">·</span>
      <button type="button" class="kf-hit rounded-sm font-medium text-ink underline" aria-label="Reset the scale" data-scale-reset @click="reset">Reset</button>
    </p>
    <ScaleFromIngredientDialog v-if="lines.length > 0" v-model:open="fromOpen" :lines="lines" @scale="setFactor" />
    <ScaleToPanDialog v-if="recipePan" v-model:open="panOpen" :recipe-pan="recipePan" @scale="setFactor" />
  </div>
</template>
