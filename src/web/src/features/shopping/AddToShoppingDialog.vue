<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import type { RecipePantryFitDetail } from '@/api'
import { parseScaleFraction } from '@/features/cookLog/cookLog'
import { startsTicked } from '@/features/pantry/pantryFit'
import { formatIngredientLabel, describeShownIngredient, parseScale, type Recipe, type UnitView, type WeightUnit } from '@/features/recipe/recipeModel'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { useShoppingList } from './useShoppingList'

const props = defineProps<{ recipe: Recipe; scale: string; units: UnitView; weightUnit?: WeightUnit; fit?: RecipePantryFitDetail | null }>()
const open = defineModel<boolean>('open', { default: false })

const { putRecipe, problem } = useShoppingList()
useErrorToast(problem)
const ticked = ref<Record<string, boolean>>({})
const working = ref(false)
const added = ref(false)
const fitted = ref(false)

const lines = computed(() =>
  props.recipe.groups.flatMap((group) =>
    group.ingredients.map((ingredient) => {
      const amount = describeShownIngredient(ingredient, parseScale(props.scale), props.units, props.weightUnit).text
      const adds = ingredient.subRecipe?.scale ? `Adds ${ingredient.subRecipe.title}'s ingredients` : null
      return { id: ingredient.id, label: [amount, formatIngredientLabel(ingredient)].filter(Boolean).join(' '), adds }
    }),
  ),
)
const none = computed(() => lines.value.every((line) => !ticked.value[line.id]))

watch(
  open,
  (now) => {
    if (!now) return
    added.value = false
    problem.value = null
    const fit = props.fit
    const fits = new Map(fit?.lines.map((line) => [line.lineId, line.fit]))
    fitted.value = !!fit
    ticked.value = Object.fromEntries(lines.value.map((line) => [line.id, fit ? startsTicked(fits.get(line.id)) : true]))
  },
  { immediate: true },
)

async function add() {
  const scale = parseScaleFraction(props.scale)
  if (!scale || working.value) return
  working.value = true
  try {
    const leftOut = lines.value.filter((line) => !ticked.value[line.id]).map((line) => line.id)
    if (await putRecipe(props.recipe.id, scale, leftOut)) added.value = true
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" title="Add to shopping list">
    <div v-if="added" class="space-y-3" data-add-to-shopping-added>
      <p>Added to the shopping list.</p>
      <RouterLink to="/shopping" class="inline-flex min-h-(--kf-target) items-center underline" data-add-to-shopping-done @click="open = false"
        >Open the shopping list</RouterLink
      >
    </div>
    <form v-else id="add-to-shopping-form" class="space-y-3" data-add-to-shopping-form @submit.prevent="add">
      <p v-if="lines.length === 0" class="text-ink-muted">This recipe has no ingredients.</p>
      <p v-else-if="fitted" class="text-sm text-ink-muted" data-add-to-shopping-fit>What you have, what has a substitute, and staples are not ticked.</p>
      <ul class="divide-y divide-line">
        <li v-for="line in lines" :key="line.id" data-add-to-shopping-line>
          <AppCheckbox v-model="ticked[line.id]" :label="line.label" data-add-to-shopping-tick />
          <p v-if="line.adds" class="ml-8 pb-2 text-sm text-ink-muted">{{ line.adds }}</p>
        </li>
      </ul>
    </form>
    <template #actions>
      <AppButton variant="secondary" :label="added ? 'Close' : 'Cancel'" @click="open = false" />
      <AppButton
        v-if="!added"
        type="submit"
        form="add-to-shopping-form"
        label="Add to list"
        :loading="working"
        :disabled="none"
        data-add-to-shopping-confirm
      />
    </template>
  </AppDialog>
</template>
