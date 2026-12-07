<script setup lang="ts">
import { computed } from 'vue'
import AppSegmentedControl from './AppSegmentedControl.vue'
import { useTheme, type ThemeChoice } from './theme'

const theme = useTheme()
const model = computed({
  get: () => theme.choice.value,
  set: (value: string | undefined) => theme.choose((value ?? 'system') as ThemeChoice),
})

const options = [
  { label: 'System', value: 'system' },
  { label: 'Light', value: 'light' },
  { label: 'Dark', value: 'dark' },
]
</script>

<template>
  <AppSegmentedControl v-model="model" label="Theme" :options="options" />
</template>
