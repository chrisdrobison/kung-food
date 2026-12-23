<script setup lang="ts">
import { computed, ref } from 'vue'
import type { RecipePantryFitDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import type { Recipe, UnitView, WeightUnit } from '@/features/recipe/recipeModel'
import AppButton from '@/ui/AppButton.vue'
import type { AppIconName } from '@/ui/icons'
import AddToShoppingDialog from './AddToShoppingDialog.vue'
import { needsConnection } from './shoppingSource'

const props = defineProps<{ recipe: Recipe; scale: string; units: UnitView; weightUnit?: WeightUnit; offline?: boolean; label?: string; describedby?: string; fit?: RecipePantryFitDetail | null; icon?: AppIconName; /** Draws no button: something else opens the dialog with `show`. */ bare?: boolean }>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const open = ref(false)
const noteId = props.describedby ?? `add-to-shopping-note-${props.recipe.id}`
defineExpose({ show: () => (open.value = true) })
</script>

<template>
  <span :class="bare ? 'contents' : 'inline-flex flex-col'">
    <AppButton
      v-if="!bare"
      variant="secondary"
      :icon="icon"
      :label="label ?? 'Add to shopping list'"
      :disabled="blocked"
      :aria-describedby="blocked ? noteId : undefined"
      data-add-to-shopping
      @click="open = true"
    />
    <span v-if="blocked && !describedby && !bare" :id="noteId" class="text-sm text-ink-muted" data-add-to-shopping-offline>{{ needsConnection }}</span>
    <AddToShoppingDialog v-model:open="open" :recipe="recipe" :scale="scale" :units="units" :weight-unit="weightUnit" :fit="fit" />
  </span>
</template>
