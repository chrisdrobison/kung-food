<script setup lang="ts">
import { computed } from 'vue'
import type { ShoppingItemDetail } from '@/api'
import type { UnitSystem } from '@/kitchen'
import { estimateWords } from '@/features/recipe/recipeView'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import { amountShown, recipesOf } from './shoppingAmount'

const props = defineProps<{ item: ShoppingItemDetail; system: UnitSystem; busy?: boolean; offline?: boolean; noteId?: string }>()
const emit = defineEmits<{ check: [checked: boolean]; delete: []; removeRecipe: [recipeId: string] }>()

const amount = computed(() => amountShown(props.item.amount, props.system))
const recipes = computed(() => recipesOf(props.item))
</script>

<template>
  <li class="py-2" data-shopping-item :data-food-id="item.foodId ?? undefined" :data-checked="item.checked">
    <div class="flex items-center gap-3">
      <AppCheckbox
        class="min-w-0 flex-1"
        :model-value="item.checked"
        :label="item.text"
        data-shopping-check
        @update:model-value="emit('check', $event)"
      />
      <span
        v-if="amount.estimate"
        role="img"
        :aria-label="estimateWords(amount.text)"
        class="shrink-0 font-medium tabular-nums"
        data-shopping-amount
        data-weight-estimate
        >{{ amount.text }}</span
      >
      <span v-else-if="amount.text" class="shrink-0 font-medium tabular-nums" data-shopping-amount>{{ amount.text }}</span>
      <AppButton
        variant="quiet"
        label="Delete"
        :aria-label="`Delete ${item.text}`"
        :disabled="busy"
        data-shopping-delete
        @click="emit('delete')"
      />
    </div>
    <p v-if="recipes.length > 0" class="mt-1 flex flex-wrap items-center gap-x-2 text-sm text-ink-muted" data-shopping-recipes>
      <span>For</span>
      <span v-for="recipe in recipes" :key="recipe.id" class="inline-flex items-center gap-1">
        <span data-shopping-recipe>{{ recipe.title }}</span>
        <AppButton
          variant="quiet"
          label="Remove"
          :aria-label="`Remove ${recipe.title} from the shopping list`"
          :disabled="busy || offline"
          :aria-describedby="offline ? noteId : undefined"
          data-shopping-remove-recipe
          @click="emit('removeRecipe', recipe.id)"
        />
      </span>
    </p>
  </li>
</template>
