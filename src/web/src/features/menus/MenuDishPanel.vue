<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { Fraction, MenuDishDetail } from '@/api'
import { formatScaleText, parseScaleFraction } from '@/features/cookLog/cookLog'
import { toRecipeYield } from '@/features/recipe/recipeFromApi'
import { parseScale } from '@/features/recipe/recipeModel'
import { computeServings, formatServingsInput, getServingsLabel, readServings, stepServings } from '@/features/recipe/servings'
import type { Rational } from '@/kitchen'
import { divide } from '@/kitchen/rational'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import AppStepper from '@/ui/AppStepper.vue'
import { isCountingServings, largestScalePart } from './menus'
import { useDishDraft } from './useDishDraft'

/** The side panel that changes how much of one dish there is, or takes it off the menu. */
const props = defineProps<{
  dish: MenuDishDetail | null
  /** "3:00 pm", when the dish is begun; null when it has no time. */
  startsAt: string | null
  online: boolean
  save: (dishId: string, scale: Fraction) => Promise<MenuDishDetail | null>
  focusAfterClose: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ takeOff: [dish: MenuDishDetail] }>()

const draft = useDishDraft(() => (open.value ? props.dish : null), props.save)

// The last dish shown stays while the panel closes.
const shown = ref(props.dish)
watch(
  () => props.dish,
  (dish) => dish && (shown.value = dish),
)
const scale = computed(() => draft.scale.value ?? shown.value?.scale ?? { numerator: 1, denominator: 1 })

const recipeYield = computed(() => (shown.value?.recipeGone ? undefined : toRecipeYield(shown.value?.yield)))
const amount = computed(() => recipeYield.value?.amount)
const servings = computed(() => (amount.value ? computeServings(amount.value, parseScale(formatScaleText(scale.value))) : null))
const label = computed(() => (isCountingServings(recipeYield.value?.unit) ? 'Serves' : getServingsLabel(recipeYield.value!)))

/** Changes the scale to the one that makes this many; a scale out of bounds is left alone. */
function setServings(next: Rational) {
  const factor = divide(next, amount.value!)
  if (factor.n <= BigInt(largestScalePart) && factor.d <= BigInt(largestScalePart)) draft.change({ numerator: Number(factor.n), denominator: Number(factor.d) })
}

const fewer = computed(() => (servings.value ? stepServings(servings.value, -1) : null))

function step(direction: 1 | -1) {
  const next = servings.value && stepServings(servings.value, direction)
  if (next) setServings(next)
}

function typeServings(text: string) {
  const typed = readServings(text)
  // A number the field would write otherwise is not touched while it is typed.
  if (typed && formatServingsInput(typed) === text.trim()) setServings(typed)
  else draft.hold()
}

function commitServings(text: string) {
  const typed = readServings(text)
  if (typed) setServings(typed)
  else draft.flush()
}

const text = ref('')
const scaleError = ref<string | undefined>()
function writeScale() {
  text.value = formatScaleText(scale.value)
  scaleError.value = undefined
}
watch([open, () => shown.value?.id], writeScale, { immediate: true })
// What is half typed stays; a scale that went back is written again.
watch(scale, (now) => {
  const typed = parseScaleFraction(text.value)
  if (typed && formatScaleText(typed) !== formatScaleText(now)) writeScale()
})

function typeScale(typed: string) {
  text.value = typed
  const fraction = parseScaleFraction(typed)
  scaleError.value = fraction ? undefined : 'Enter the scale as a whole number or a fraction, such as 2 or 1/3.'
  if (fraction) draft.change(fraction)
  else draft.hold()
}

function takeOff() {
  draft.flush()
  emit('takeOff', shown.value!)
}

watch(open, (now) => now || draft.flush())
</script>

<template>
  <AppSidePanel v-model:open="open" beside :title="shown?.title ?? ''" :content-key="shown?.id" :focus-after-close="focusAfterClose">
    <div v-if="shown" class="space-y-4" data-dish-panel>
      <p v-if="shown.recipeGone" class="text-ink-muted">Recipe gone</p>
      <template v-else-if="amount && servings">
        <section class="space-y-1.5">
          <h3 class="text-sm font-semibold">{{ label }}</h3>
          <AppStepper
            name="servings"
            :label="label === 'Serves' ? 'Servings' : label"
            unit=""
            :value="formatServingsInput(servings)"
            :fewer-disabled="!online || fewer === null"
            :inert="!online"
            :class="!online && 'opacity-60'"
            data-dish-servings
            @fewer="step(-1)"
            @more="step(1)"
            @commit="commitServings"
            @typed="typeServings"
          />
        </section>
      </template>
      <AppField v-else :model-value="text" label="Scale" name="scale" :error="scaleError" :disabled="!online" autocomplete="off" @update:model-value="typeScale" />
      <div v-if="startsAt" class="space-y-0.5">
        <p class="font-semibold" data-dish-start>Start at {{ startsAt }}</p>
        <p class="text-sm text-ink-muted">A big batch can take longer.</p>
      </div>
      <div class="border-t border-line pt-3">
        <AppButton variant="quiet" icon="lucide:x" class="text-tone-bad-ink" label="Take it off the menu" :disabled="!online" data-dish-take-off @click="takeOff" />
      </div>
    </div>
    <template #foot>
      <AppButton class="flex-1" label="Done" data-dish-done @click="open = false" />
    </template>
  </AppSidePanel>
</template>
