<script setup lang="ts">
import { computed } from 'vue'
import type { ShoppingItemDetail } from '@/api'
import type { UnitSystem } from '@/kitchen'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import ShoppingAmount from './ShoppingAmount.vue'
import { formatItemAmount } from './shoppingAmount'

const props = defineProps<{
  item: ShoppingItemDetail
  system: UnitSystem
  /** The recipes named under the item. */
  recipes?: { id: string; title: string }[]
  /** What stands under the item when no recipes do. */
  words?: string | null
  /** The item's panel is open. */
  selected?: boolean
}>()
const emit = defineEmits<{ check: [checked: boolean]; open: [] }>()

const amount = computed(() => formatItemAmount(props.item, props.system))
</script>

<template>
  <li
    class="relative flex items-center gap-1 [--kf-check:1.375rem] max-lg:[--kf-check:1.75rem]"
    :class="selected ? '-mx-2.5 rounded-xl bg-accent-soft px-2.5' : ''"
    data-shopping-item
    :data-item-id="item.id"
    :data-food-id="item.foodId ?? undefined"
    :data-checked="item.checked"
    :data-selected="selected || undefined"
  >
    <AppCheckbox class="min-w-0 flex-1" stretch :model-value="item.checked" :label="item.text" data-shopping-check @update:model-value="emit('check', $event)">
      <template #label>
        <span class="flex min-h-14 w-full min-w-0 items-center gap-x-3 py-1.5 pl-1">
          <span class="min-w-0 flex-1 leading-tight">
            <span class="block text-base font-semibold [overflow-wrap:anywhere] pointer-coarse:text-[1.0625rem]" data-shopping-name>{{ item.text }}</span>
            <template v-if="recipes?.length">
              <span class="sr-only">, for </span>
              <span class="mt-0.5 block truncate text-sm font-normal text-ink-muted" data-shopping-recipes
                ><template v-for="(recipe, index) in recipes" :key="recipe.id"
                  ><template v-if="index > 0">, </template><span data-shopping-recipe>{{ recipe.title }}</span></template
                ></span
              >
            </template>
            <template v-else-if="words">
              <span class="sr-only">, </span>
              <span class="mt-0.5 block truncate text-sm font-normal text-ink-muted" data-shopping-words>{{ words }}</span>
            </template>
          </span>
          <template v-if="amount.text">
            <span class="sr-only">, </span>
            <ShoppingAmount :amount="amount" class="max-w-[45%] shrink-0 text-right text-base font-bold tabular-nums" data-shopping-amount />
          </template>
        </span>
      </template>
    </AppCheckbox>
    <AppIconButton class="-mr-2.5 text-ink-muted" icon="lucide:ellipsis" :label="`More for ${item.text}`" data-shopping-menu @click="emit('open')" />
  </li>
</template>
