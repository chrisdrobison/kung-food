<script setup lang="ts">
import AppInfo from '@/ui/AppInfo.vue'

defineProps<{ id: string; title: string; infoLabel?: string; infoAttrs?: Record<string, string> }>()
</script>

<template>
  <section :aria-labelledby="id" class="border-t border-line py-4 lg:grid lg:grid-cols-[12.5rem_minmax(0,1fr)] lg:gap-x-6">
    <div class="flex min-h-(--kf-control) items-center gap-1 lg:min-h-(--kf-row) lg:self-start">
      <h2 :id="id" class="text-base font-semibold">{{ title }}</h2>
      <AppInfo v-if="$slots.info" :label="infoLabel ?? `About ${title.toLowerCase()}`" v-bind="infoAttrs">
        <slot name="info" />
      </AppInfo>
    </div>
    <div class="min-w-0 pt-1 lg:pt-0">
      <slot />
    </div>
  </section>
</template>
