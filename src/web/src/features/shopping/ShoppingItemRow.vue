<script setup lang="ts">
import { computed } from 'vue'
import type { ShoppingItemDetail } from '@/api'
import type { UnitSystem } from '@/kitchen'
import { formatSpokenEstimate } from '@/features/recipe/recipeModel'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { formatShownAmount, listRecipes } from './shoppingAmount'

const props = defineProps<{ item: ShoppingItemDetail; system: UnitSystem; busy?: boolean; offline?: boolean }>()
const emit = defineEmits<{ check: [checked: boolean]; delete: []; removeRecipe: [recipeId: string] }>()

const amount = computed(() => formatShownAmount(props.item.amount, props.system))
const recipes = computed(() => listRecipes(props.item))

const menu = computed<MenuItem[]>(() => [
  ...recipes.value.map((recipe) => ({
    label: `Remove ${recipe.title} from the list`,
    disabled: props.busy || props.offline,
    data: { 'data-shopping-remove-recipe': '', 'data-recipe-id': recipe.id },
    onSelect: () => emit('removeRecipe', recipe.id),
  })),
  { label: 'Delete', danger: true, disabled: props.busy, data: { 'data-shopping-delete': '' }, onSelect: () => emit('delete') },
])
</script>

<template>
  <li class="relative flex min-h-(--kf-row) items-center gap-1" data-shopping-item :data-food-id="item.foodId ?? undefined" :data-checked="item.checked">
    <AppCheckbox class="min-w-0 flex-1" stretch :model-value="item.checked" :label="item.text" data-shopping-check @update:model-value="emit('check', $event)">
      <template #label>
        <span class="flex w-full min-w-0 items-baseline gap-x-2">
          <span class="min-w-0 font-normal [overflow-wrap:anywhere] pointer-coarse:text-base" :class="item.checked ? 'text-ink-muted line-through' : ''" data-shopping-name>{{ item.text }}</span>
          <template v-if="recipes.length > 0">
            <span class="sr-only">, for </span>
            <span class="min-w-16 flex-1 truncate text-xs font-normal text-ink-muted" data-shopping-recipes
              ><template v-for="(recipe, index) in recipes" :key="recipe.id"
                ><template v-if="index > 0">, </template><span data-shopping-recipe>{{ recipe.title }}</span></template
              ></span
            >
          </template>
          <template v-if="amount.text">
            <span class="sr-only">, </span>
            <span
              v-if="amount.estimate"
              role="img"
              :aria-label="formatSpokenEstimate(amount.text)"
              class="ml-auto shrink-0 font-medium tabular-nums"
              data-shopping-amount
              data-weight-estimate
              >{{ amount.text }}</span
            >
            <span v-else class="ml-auto shrink-0 font-medium tabular-nums" data-shopping-amount>{{ amount.text }}</span>
          </template>
        </span>
      </template>
    </AppCheckbox>
    <AppMenu :label="`More for ${item.text}`" :items="menu">
      <template #trigger><AppIconButton icon="lucide:ellipsis" :label="`More for ${item.text}`" data-shopping-menu /></template>
    </AppMenu>
  </li>
</template>
