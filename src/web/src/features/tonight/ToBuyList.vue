<script setup lang="ts">
import { RouterLink } from 'vue-router'
import AppIcon from '@/ui/AppIcon.vue'
import type { TypeToBuy } from './tonight'

defineProps<{ total: number; types: TypeToBuy[]; phone: boolean }>()
</script>

<template>
  <div v-if="phone" data-to-buy>
    <RouterLink v-if="total > 0" to="/shopping" class="flex min-h-13 items-center justify-between border-t border-line font-semibold no-underline">
      {{ total }} to buy
      <AppIcon name="lucide:chevron-right" class="size-5 text-ink-muted" aria-hidden="true" />
    </RouterLink>
    <p v-else class="border-t border-line py-3.5">Nothing to buy.</p>
  </div>
  <section v-else aria-label="To buy" data-to-buy>
    <h2 class="mb-3 text-[1.375rem] leading-tight font-bold">To buy</h2>
    <ul v-if="total > 0">
      <li v-for="type in types" :key="type.name" class="flex min-h-10.5 items-center justify-between gap-3 border-t border-line text-[0.9375rem]">
        <span class="min-w-0 break-words">{{ type.name }}</span>
        <span class="text-ink-muted tabular-nums">{{ type.count }}</span>
      </li>
    </ul>
    <p v-else class="border-t border-line py-2.5 text-[0.9375rem]">Nothing to buy.</p>
  </section>
</template>
