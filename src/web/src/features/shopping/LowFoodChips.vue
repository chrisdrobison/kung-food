<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import type { LowFood } from './lowFoods'

const props = defineProps<{ foods: LowFood[] }>()
const emit = defineEmits<{ add: [name: string] }>()

const shownFirst = 3
const all = ref(false)
const shown = computed(() => (all.value ? props.foods : props.foods.slice(0, shownFirst)))
const more = computed(() => props.foods.length - shown.value.length)
</script>

<template>
  <ul v-if="foods.length > 0" class="flex flex-wrap items-center gap-2.5" aria-label="Low and out in the pantry">
    <li v-for="food in shown" :key="food.id ?? food.name">
      <button
        type="button"
        class="kf-hit inline-flex min-h-(--kf-control) items-center gap-1.5 rounded-full border pr-3.5 pl-2.5 text-left text-[0.9375rem] font-semibold [overflow-wrap:anywhere]"
        :class="food.state === 'Out' ? 'border-tone-bad-ink text-tone-bad-ink' : 'border-tone-caution-ink text-tone-caution-ink'"
        :aria-label="`Add ${food.name.toLowerCase()}, ${food.state.toLowerCase()} in the pantry`"
        data-shopping-chip
        @click="emit('add', food.name)"
      >
        <AppIcon name="lucide:plus" class="size-4.5 shrink-0" aria-hidden="true" />{{ food.name }}: {{ food.state.toLowerCase() }}
      </button>
    </li>
    <li v-if="more > 0"><AppButton variant="quiet" :label="`${more} more`" data-shopping-more-chips @click="all = true" /></li>
  </ul>
</template>
