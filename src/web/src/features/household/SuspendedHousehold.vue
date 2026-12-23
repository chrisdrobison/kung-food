<script setup lang="ts">
import { suspendedSentence } from './householdSuspended'
</script>

<template>
  <section class="mx-auto max-w-xl px-4 py-16 text-center" data-household-suspended>
    <h1 class="text-title font-semibold">{{ suspendedSentence }}</h1>
  </section>
</template>
