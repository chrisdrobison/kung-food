import { computed, type Ref } from 'vue'
import { ratioToString, calculateServingsFactor, type Rational } from '@/kitchen'
import { findPanInSteps, formatPanInput } from './panReader'
import { parseScale, type IngredientGroup, type RecipeYield, type StepGroup } from './recipeModel'
import { listAnchorLines } from './scaleFromIngredient'
import { computeServings, getServingsBase } from './servings'

export interface Scalable {
  recipeYield?: RecipeYield
  groups?: IngredientGroup[]
  stepGroups?: StepGroup[]
}

/** The ways a recipe can be scaled: by its servings, from a line with an amount, and to a pan its steps name. */
export function useScaling(props: Scalable, scale: Ref<string>) {
  const factor = computed(() => parseScale(scale.value))
  const base = computed(() => getServingsBase(props.recipeYield))
  const servings = computed(() => (base.value ? computeServings(base.value, factor.value) : null))
  const lines = computed(() => listAnchorLines(props.groups ?? []))
  const recipePan = computed(() => {
    const pan = findPanInSteps((props.stepGroups ?? []).flatMap((group) => group.steps.map((step) => step.text)))
    return pan ? formatPanInput(pan) : null
  })

  const setFactor = (wanted: Rational) => (scale.value = ratioToString(wanted))
  const setServings = (wanted: Rational) => setFactor(calculateServingsFactor(base.value!, wanted))

  return { factor, servings, lines, recipePan, setFactor, setServings }
}
