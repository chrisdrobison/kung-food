<script setup lang="ts">
import { useId } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'

const open = defineModel<boolean>('open', { default: false })

defineProps<{
  count: number
  /** Docked above the add field on a phone, where the rows scroll. */
  docked: boolean
  disabled: boolean
}>()
const emit = defineEmits<{ putAway: [] }>()

const listId = useId()
</script>

<template>
  <section aria-label="Cart" :class="docked ? '' : 'rounded-[14px] bg-tint px-5 py-2.5'" data-shopping-cart>
    <div class="flex flex-wrap items-center gap-x-3 gap-y-1">
      <button
        type="button"
        class="flex min-h-12 min-w-44 flex-1 items-center gap-2.5 text-left text-[1.0625rem] font-semibold"
        :class="docked ? 'text-primary' : ''"
        :aria-expanded="open"
        :aria-controls="open ? listId : undefined"
        data-shopping-cart-toggle
        @click="open = !open"
      >
        <AppIcon name="lucide:shopping-cart" class="size-5 shrink-0" aria-hidden="true" />
        <span>{{ count }} in the cart</span>
        <AppIcon :name="open ? 'lucide:chevron-up' : 'lucide:chevron-down'" class="size-5 shrink-0" aria-hidden="true" />
      </button>
      <AppButton
        :variant="docked ? 'quiet' : 'secondary'"
        :class="docked ? 'text-primary' : 'bg-surface'"
        :icon="docked ? undefined : 'lucide:refrigerator'"
        :label="docked ? 'Put away' : 'Put them away'"
        :disabled="disabled"
        data-shopping-put-away
        @click="emit('putAway')"
      />
    </div>
    <!-- Room for the rows' own margins and focus rings, which a scrolling box would cut. -->
    <ul v-if="open" :id="listId" class="-mx-2.5 divide-y divide-line border-t border-line px-2.5" :class="docked ? 'max-h-[40dvh] overflow-y-auto' : ''">
      <slot />
    </ul>
  </section>
</template>
