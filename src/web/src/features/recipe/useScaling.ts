import { computed, type Ref } from 'vue'
import { ratioToString, servingsFactor, type Ratio } from '@/kitchen'
import { panInSteps, panText } from './panReader'
import { parseScale, type IngredientGroup, type RecipeYield, type StepGroup } from './recipeView'
import { anchorLines } from './scaleFromIngredient'
import { servingsAt, servingsBase } from './servings'

export interface Scalable {
  recipeYield?: RecipeYield
  groups?: IngredientGroup[]
  stepGroups?: StepGroup[]
}

/** The ways a recipe can be scaled: by its servings, from a line with an amount, and to a pan its steps name. */
export function useScaling(props: Scalable, scale: Ref<string>) {
  const factor = computed(() => parseScale(scale.value))
  const base = computed(() => servingsBase(props.recipeYield))
  const servings = computed(() => (base.value ? servingsAt(base.value, factor.value) : null))
  const lines = computed(() => anchorLines(props.groups ?? []))
  const recipePan = computed(() => {
    const pan = panInSteps((props.stepGroups ?? []).flatMap((group) => group.steps.map((step) => step.text)))
    return pan ? panText(pan) : null
  })

  const setFactor = (wanted: Ratio) => (scale.value = ratioToString(wanted))
  const setServings = (wanted: Ratio) => setFactor(servingsFactor(base.value!, wanted))

  return { factor, servings, lines, recipePan, setFactor, setServings }
}
