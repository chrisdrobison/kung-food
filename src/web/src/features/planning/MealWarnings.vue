<script setup lang="ts">
import { computed } from 'vue'
import type { RecipeFoodConflictDetail } from '@/api'
import AppIcon from '@/ui/AppIcon.vue'
import { listShortWarnings } from './shortWarnings'

// `boxed` draws each warning in a box of its tone with an icon: everywhere, or with "lg" only in the week's columns.
const props = defineProps<{ conflicts: readonly RecipeFoodConflictDetail[]; boxed?: boolean | 'lg' }>()

const warnings = computed(() => listShortWarnings(props.conflicts))

/** The classes of a warning's box, which a row of the plan below 64rem goes without. */
function chooseBox(allergy: boolean) {
  if (props.boxed === 'lg')
    return ['block lg:flex lg:items-start lg:gap-0.5 lg:rounded-md lg:border lg:px-1 lg:py-1', allergy ? 'lg:border-tone-bad-line lg:bg-tone-bad' : 'lg:border-tone-caution-line lg:bg-tone-caution']
  if (!props.boxed) return 'block'
  return ['flex items-start gap-1 rounded-md border px-1.5 py-1', allergy ? 'border-tone-bad-line bg-tone-bad' : 'border-tone-caution-line bg-tone-caution']
}
</script>

<template>
  <span
    v-for="warning in warnings"
    :key="warning.key"
    class="text-sm break-words [overflow-wrap:anywhere]"
    :class="[warning.allergy ? 'font-bold text-tone-bad-ink' : 'text-tone-caution-ink', chooseBox(warning.allergy)]"
    data-meal-warning
  >
    <AppIcon v-if="boxed" :name="warning.allergy ? 'lucide:triangle-alert' : 'lucide:info'" class="mt-0.5 size-3.5 shrink-0" :class="boxed === 'lg' ? 'max-lg:hidden' : ''" aria-hidden="true" />
    <span class="min-w-0"><span v-if="warning.allergy" class="sr-only">Allergy. </span>{{ warning.text }}</span>
  </span>
</template>
