<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { fractionOfScale } from '@/features/cookLog/cookLog'
import { factorWords } from '@/features/recipe/servings'
import { ingredientLabel, ingredientShown, parseScale, type Recipe, type UnitView, type WeightUnit } from '@/features/recipe/recipeView'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useShoppingList } from './useShoppingList'

const props = defineProps<{ recipe: Recipe; scale: string; units: UnitView; weightUnit?: WeightUnit }>()
const open = defineModel<boolean>('open', { default: false })

const { putRecipe, problem } = useShoppingList()
const ticked = ref<Record<string, boolean>>({})
const working = ref(false)
const added = ref(false)

const lines = computed(() =>
  props.recipe.groups.flatMap((group) =>
    group.ingredients.map((ingredient) => {
      const amount = ingredientShown(ingredient, parseScale(props.scale), props.units, props.weightUnit).text
      return { id: ingredient.id, label: [amount, ingredientLabel(ingredient)].filter(Boolean).join(' ') }
    }),
  ),
)
const none = computed(() => lines.value.every((line) => !ticked.value[line.id]))
const scaleWords = computed(() => (props.scale === '1' ? null : factorWords(parseScale(props.scale))))

watch(
  open,
  (now) => {
    if (!now) return
    added.value = false
    problem.value = null
    ticked.value = Object.fromEntries(lines.value.map((line) => [line.id, true]))
  },
  { immediate: true },
)

async function add() {
  const scale = fractionOfScale(props.scale)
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
  <AppDialog v-model:open="open" title="Add to shopping list" :description="`Choose what ${recipe.title} adds.`">
    <div v-if="added" class="space-y-3" data-add-to-shopping-added>
      <p>Added to the shopping list.</p>
      <RouterLink to="/shopping" class="inline-flex min-h-(--kf-target) items-center underline" data-add-to-shopping-done @click="open = false"
        >Open the shopping list</RouterLink
      >
    </div>
    <form v-else id="add-to-shopping-form" class="space-y-3" data-add-to-shopping-form @submit.prevent="add">
      <p v-if="scaleWords" class="text-sm text-ink-muted">Scaled by {{ scaleWords }}</p>
      <p v-if="lines.length === 0" class="text-ink-muted">This recipe has no ingredients.</p>
      <ul class="divide-y divide-line">
        <li v-for="line in lines" :key="line.id" data-add-to-shopping-line>
          <AppCheckbox v-model="ticked[line.id]" :label="line.label" data-add-to-shopping-tick />
        </li>
      </ul>
      <AppAlert v-if="problem">{{ problem }}</AppAlert>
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
