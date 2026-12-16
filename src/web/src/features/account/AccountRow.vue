<script setup lang="ts">
defineProps<{
  name?: string
  /** On a phone the value goes under the name, for a value that is long. */
  stack?: boolean
}>()
</script>

<template>
  <li
    :class="[
      'grid min-h-(--kf-row) items-center gap-x-3 py-1',
      stack
        ? 'grid-cols-[minmax(0,1fr)_auto] sm:grid-cols-[11rem_minmax(0,1fr)_auto]'
        : 'grid-cols-[minmax(0,8rem)_minmax(0,1fr)_auto] sm:grid-cols-[11rem_minmax(0,1fr)_auto]',
    ]"
  >
    <div class="col-start-1 row-start-1 min-w-0 font-medium break-words"><slot name="name">{{ name }}</slot></div>
    <div
      v-if="$slots.default"
      :class="[
        'min-w-0 break-words text-ink-muted',
        stack ? 'col-span-2 row-start-2 pb-1 sm:col-span-1 sm:col-start-2 sm:row-start-1 sm:pb-0' : 'col-start-2 row-start-1',
        !stack && !$slots.action ? 'col-end-4' : '',
      ]"
    >
      <slot />
    </div>
    <div v-if="$slots.action" :class="['row-start-1 flex items-center justify-self-end', stack ? 'col-start-2 sm:col-start-3' : 'col-start-3']">
      <slot name="action" />
    </div>
  </li>
</template>
