<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import { usePanelFoot } from './panelFoot'

const { target, close } = usePanelFoot()
</script>

<template>
  <Teleport v-if="target" :to="target">
    <slot><AppButton class="flex-1" label="Done" data-panel-done @click="close" /></slot>
  </Teleport>
</template>
