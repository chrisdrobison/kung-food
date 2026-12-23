<script setup lang="ts">
import UTabs from '@nuxt/ui/components/Tabs.vue'

type TabItem = { label: string; value: string }

const model = defineModel<string>()

defineProps<{ items: TabItem[] }>()
defineSlots<{ default?: (props: { item: TabItem }) => unknown }>()
</script>

<template>
  <UTabs
    v-model="model"
    :items="items"
    :content="Boolean($slots.default)"
    variant="link"
    size="md"
    class="w-full"
    :ui="{ trigger: 'kf-hit min-h-(--kf-control) min-w-(--kf-control) justify-center text-(length:--kf-control-text)', indicator: 'bg-(--kf-link)' }"
  >
    <template v-if="$slots.default" #content="{ item }">
      <slot :item="item as TabItem" />
    </template>
  </UTabs>
</template>
