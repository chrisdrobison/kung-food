<script setup lang="ts">
import { RouterLink } from 'vue-router'
</script>

<template>
  <div class="mx-auto max-w-[30rem] p-6 text-center">
    <h1 class="text-title font-semibold">Page not found.</h1>
    <RouterLink to="/recipes" class="mt-4 inline-flex min-h-(--kf-hit) items-center font-medium text-primary underline">
      Back to recipes
    </RouterLink>
  </div>
</template>
