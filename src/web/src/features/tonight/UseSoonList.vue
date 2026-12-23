<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { FoodToUse } from './tonight'

defineProps<{ foods: FoodToUse[]; more: number; phone: boolean }>()

const tones = { bad: 'font-semibold text-tone-bad-ink', caution: 'font-semibold text-tone-caution-ink', muted: 'text-ink-muted' }
</script>

<template>
  <section aria-label="Use soon" data-use-soon>
    <h2 v-if="!phone" class="mb-3 text-[1.375rem] leading-tight font-bold">Use soon</h2>
    <ul v-if="foods.length > 0">
      <li v-for="food in foods" :key="food.id" class="flex items-center justify-between gap-3 border-t border-line" :class="phone ? 'min-h-13 py-2' : 'min-h-10.5 text-[0.9375rem]'">
        <span v-if="phone" class="min-w-0 break-words"><strong class="font-semibold">{{ food.name }}</strong> in the {{ food.location }}</span>
        <span v-else class="min-w-0 break-words">{{ food.name }}</span>
        <span class="whitespace-nowrap" :class="tones[food.tone]">{{ phone ? food.rowWords : food.words }}</span>
      </li>
    </ul>
    <p v-else class="border-t border-line py-2.5" :class="phone ? '' : 'text-[0.9375rem]'">Nothing to use up this week.</p>
    <RouterLink v-if="more > 0" to="/pantry" class="inline-flex min-h-11 items-center text-sm font-semibold text-primary underline">{{ more }} more in the pantry</RouterLink>
  </section>
</template>
