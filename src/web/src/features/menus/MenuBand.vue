<script setup lang="ts">
import type { NextStep } from './menuTimes'

/** What comes next on the day of a menu. */
defineProps<{ step: NextStep }>()
</script>

<template>
  <div class="rounded-xl bg-tone-caution px-4 py-3.5 lg:flex lg:items-baseline lg:justify-between lg:gap-6 lg:px-5 lg:py-4" data-menu-band>
    <p class="min-w-0 font-heading text-[1.3125rem] leading-tight font-bold [overflow-wrap:anywhere] lg:text-2xl" data-menu-next>{{ step.words }}</p>
    <p class="mt-2 shrink-0 font-semibold lg:mt-0" data-menu-next-when>{{ step.when }}</p>
  </div>
</template>
