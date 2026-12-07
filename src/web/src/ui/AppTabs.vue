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
    size="lg"
    class="w-full"
    :ui="{ trigger: 'min-h-11 min-w-11 justify-center' }"
  >
    <template v-if="$slots.default" #content="{ item }">
      <slot :item="item as TabItem" />
    </template>
  </UTabs>
</template>
