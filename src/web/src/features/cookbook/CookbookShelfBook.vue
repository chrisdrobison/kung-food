<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { CookbookColour, CookbookCoverDetail } from '@/api'
import { formatNewCount } from '@/features/cookbookActivity/cookbookActivityText'
import CookbookCover from './CookbookCover.vue'

/** A cookbook on the shelf: one link with its book and, under it, how many recipes it holds and who has it or whom it is from. */
defineProps<{
  to: string
  name: string
  colour: CookbookColour
  cover: CookbookCoverDetail | null
  count: string
  householdId: string | null
  /** Set for a cookbook another household shares. */
  cookbookId?: string
  newCount?: number
  /** "Shared with …" or "From …". */
  who?: string | null
}>()
</script>

<template>
  <RouterLink :to="to" class="block min-h-(--kf-target) no-underline">
    <span class="sr-only" data-cookbook-row-name>{{ name }}</span>
    <CookbookCover :name="name" :colour="colour" :cover="cover" :household-id="householdId" :cookbook-id="cookbookId" sizes="(min-width: 40rem) 16rem, 45vw" />
    <span class="mt-3 block text-[0.9375rem] font-semibold text-ink">
      <span data-cookbook-row-count>{{ count }}</span><template v-if="newCount"><span class="text-cook-text">, <span data-cookbook-row-new>{{ formatNewCount(newCount) }}</span></span></template>
    </span>
    <span v-if="who" class="block text-sm [overflow-wrap:anywhere] text-ink-muted" data-cookbook-row-who>{{ who }}</span>
  </RouterLink>
</template>
