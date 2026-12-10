<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import CookbookFormDialog from '@/features/cookbook/CookbookFormDialog.vue'
import { takeCookbookNotice } from '@/features/cookbook/cookbookNotice'
import { failureMessage, recipeCount } from '@/features/cookbook/cookbookSource'
import { useCookbookList } from '@/features/cookbook/useCookbooks'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const { status, data: cookbooks, failure, retry } = useCookbookList()
const notice = takeCookbookNotice()
const router = useRouter()
const creating = ref(false)

const created = (cookbook: { id: string }) => router.push(`/cookbooks/${cookbook.id}`)
</script>

<template>
  <div class="p-4 md:p-6">
    <RouterLink to="/recipes" class="inline-flex min-h-11 items-center underline">Recipes</RouterLink>
    <h1 class="text-2xl font-semibold">Cookbooks</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />
    <AppAlert v-if="notice" tone="good" class="mt-4 sm:max-w-xl" data-cookbook-notice>{{ notice }}</AppAlert>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading cookbooks…</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your cookbooks" data-cookbooks-failed>{{ failure ? failureMessage(failure) : '' }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <div v-else class="mt-4 space-y-3 sm:max-w-xl">
      <div v-if="cookbooks?.length === 0" class="space-y-3" data-cookbooks-empty>
        <p class="text-ink-muted">A cookbook is a named, ordered collection of your household's recipes. You have none yet.</p>
      </div>
      <AppButton label="New cookbook" data-new-cookbook @click="creating = true" />
      <ul v-if="cookbooks?.length" class="grid gap-3" data-cookbook-list>
        <li v-for="cookbook in cookbooks" :key="cookbook.id">
          <RouterLink
            :to="`/cookbooks/${cookbook.id}`"
            class="block min-h-11 rounded-lg border border-line bg-surface p-3"
            data-cookbook-row
          >
            <span class="block text-lg font-semibold break-words">{{ cookbook.name }}</span>
            <span v-if="cookbook.description" class="block break-words text-sm text-ink-muted">{{ cookbook.description }}</span>
            <span class="block text-sm text-ink-muted" data-cookbook-row-count>{{ recipeCount(cookbook.recipeCount) }}</span>
          </RouterLink>
        </li>
      </ul>
    </div>

    <CookbookFormDialog v-model:open="creating" @saved="created" />
  </div>
</template>
