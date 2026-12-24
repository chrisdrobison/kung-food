<script setup lang="ts">
import { computed } from 'vue'
import type { ShoppingListDetail } from '@/api'
import ShoppingAmount from '@/features/shopping/ShoppingAmount.vue'
import { formatAisleTitle, formatShownAmount } from '@/features/shopping/shoppingAmount'
import { readShoppingUnits } from '@/features/shopping/shoppingUnits'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'

const props = defineProps<{
  /** Null until the list is read. */
  list: ShoppingListDetail | null
  count: number
  /** What a held recipe would add; it takes the place of what is to put on. */
  adds: string | null
  putOn: string | null
  marked: ReadonlySet<string>
  chooseOff: boolean
  chooseDescribedBy?: string
}>()
const emit = defineEmits<{ choose: [] }>()

const system = readShoppingUnits()
const groups = computed(() =>
  (props.list?.aisles ?? [])
    .map((group) => ({
      title: formatAisleTitle(group.aisle),
      things: group.items.filter((item) => !item.checked).map((item) => ({ id: item.id, text: item.text, amount: formatShownAmount(item.amount, system) })),
    }))
    .filter((group) => group.things.length > 0),
)
</script>

<template>
  <aside aria-label="Shopping" class="sticky top-0 flex h-dvh w-62.5 shrink-0 flex-col self-start border-l border-line" data-plan-list>
    <div class="flex items-baseline justify-between gap-3 px-5.5 pt-8">
      <h2 class="font-heading text-[1.625rem] leading-[1.12] font-bold">Shopping</h2>
      <span v-if="list" class="font-heading text-[2.125rem] leading-none font-extrabold tabular-nums" data-plan-list-count>{{ count }}</span>
    </div>
    <p class="mt-1 min-h-7 px-5.5 text-[0.9375rem] font-semibold text-primary" data-plan-list-line>
      <span role="status" data-plan-list-adds>{{ adds }}</span>
      <span v-if="!adds && putOn" class="flex items-center gap-1" data-plan-put-on><AppIcon name="lucide:plus" class="size-4 shrink-0" aria-hidden="true" />{{ putOn }}</span>
    </p>

    <!-- Focusable so the keyboard can scroll it. -->
    <div class="min-h-0 flex-1 overflow-y-auto pb-2 focus-visible:-outline-offset-2" tabindex="0" role="group" aria-label="Things to buy">
      <p v-if="list && groups.length === 0" class="px-5.5 pt-3 text-ink-muted">Nothing to buy.</p>
      <section v-for="group in groups" :key="group.title" class="pt-3">
        <h3 class="px-5.5 pb-1 font-heading text-[1.0625rem] font-bold">{{ group.title }}</h3>
        <ul>
          <li
            v-for="thing in group.things"
            :key="thing.id"
            class="flex min-h-9 items-center justify-between gap-2.5 px-5.5 py-1 text-[0.9375rem]"
            :class="adds && marked.has(thing.id) ? 'bg-accent-soft font-bold text-accent-soft-ink' : ''"
            data-plan-list-item
            :data-marked="marked.has(thing.id) || undefined"
          >
            <span class="flex min-w-0 items-center gap-1">
              <template v-if="marked.has(thing.id)">
                <AppIcon v-if="!adds" name="lucide:plus" class="size-3.5 shrink-0 text-primary" aria-hidden="true" /><span class="sr-only">Not on the list yet: </span>
              </template>
              <span class="min-w-0 [overflow-wrap:anywhere]">{{ thing.text }}</span>
            </span>
            <ShoppingAmount v-if="thing.amount.text" :amount="thing.amount" class="max-w-[55%] shrink-0 text-right tabular-nums" />
          </li>
        </ul>
      </section>
    </div>

    <div class="px-5.5 pt-3.5 pb-7">
      <AppButton
        variant="secondary"
        label="Choose what to buy"
        class="w-full"
        :disabled="chooseOff"
        :aria-describedby="chooseDescribedBy"
        data-plan-shop
        data-plan-shop-from="column"
        @click="emit('choose')"
      />
    </div>
  </aside>
</template>
