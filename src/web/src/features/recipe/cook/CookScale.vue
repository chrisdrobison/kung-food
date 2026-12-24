<script setup lang="ts">
import { computed, ref } from 'vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import RecipeScale from '../RecipeScale.vue'
import { amountViews, type Recipe, type UnitView, type WeightUnit } from '../recipeModel'
import { describeCookScale, getServingsLabel, stepServings } from '../servings'
import { useScaling } from '../useScaling'

const props = defineProps<{ recipe: Recipe }>()
const scale = defineModel<string>('scale', { required: true })
const units = defineModel<UnitView>('units', { required: true })
const weightUnit = defineModel<WeightUnit>('weightUnit', { required: true })

const { factor, servings, setServings } = useScaling(
  {
    get recipeYield() {
      return props.recipe.yield
    },
    groups: props.recipe.groups,
    stepGroups: props.recipe.stepGroups,
  },
  scale,
)

const open = ref(false)
const words = computed(() => describeCookScale(props.recipe.yield, factor.value))
const label = computed(() => (props.recipe.yield ? getServingsLabel(props.recipe.yield).toLowerCase() : ''))
const fewer = computed(() => (servings.value ? stepServings(servings.value, -1) : null))
const more = computed(() => (servings.value ? stepServings(servings.value, 1) : null))

const unitOptions = amountViews.map((option) => ({ label: option.label, value: option.label }))
const view = computed({
  get: () => amountViews.find((option) => option.units === units.value && (option.units !== 'weight' || option.weightUnit === weightUnit.value))!.label,
  set: (wanted) => {
    const option = amountViews.find((candidate) => candidate.label === wanted)!
    units.value = option.units
    if (option.weightUnit) weightUnit.value = option.weightUnit
  },
})
</script>

<template>
  <div data-cook-scale>
    <div class="flex items-center gap-1.5">
      <p class="min-w-0 flex-1 text-lg font-semibold break-words" data-servings-shown>{{ words }}</p>
      <template v-if="servings && !open">
        <AppIconButton class="size-12 rounded-xl" variant="secondary" full icon="lucide:minus" :label="`Fewer ${label}`" :disabled="!fewer" @click="fewer && setServings(fewer)" />
        <AppIconButton class="size-12 rounded-xl" variant="secondary" full icon="lucide:plus" :label="`More ${label}`" @click="more && setServings(more)" />
      </template>
      <AppIconButton class="size-12 rounded-xl" full icon="lucide:ellipsis" label="Scale and units" :aria-expanded="open" data-scale-button @click="open = !open" />
    </div>
    <div v-if="open" class="mt-3 grid grid-cols-[minmax(0,1fr)] gap-3">
      <RecipeScale v-model="scale" :recipe-yield="recipe.yield" :groups="recipe.groups" :step-groups="recipe.stepGroups" portal="#kf-night" large />
      <AppSegmentedControl v-model="view" label="Units" :options="unitOptions" large />
    </div>
  </div>
</template>
