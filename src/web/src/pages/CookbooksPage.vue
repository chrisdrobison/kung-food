<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import CookbookFormDialog from '@/features/cookbook/CookbookFormDialog.vue'
import CookbookTile from '@/features/cookbook/CookbookTile.vue'
import { takeCookbookNotice } from '@/features/cookbook/cookbookNotice'
import { failureMessage, recipeCount } from '@/features/cookbook/cookbookSource'
import { useCookbookList } from '@/features/cookbook/useCookbooks'
import { useCookbookActivity } from '@/features/cookbookActivity/useCookbookActivity'
import { useSharedCookbookList } from '@/features/cookbookSharing/useSharedCookbooks'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const { status, data: cookbooks, failure, retry } = useCookbookList()
const { data: shared } = useSharedCookbookList()
const activity = useCookbookActivity()
const notice = takeCookbookNotice()
const router = useRouter()
const creating = ref(false)

const created = (cookbook: { id: string }) => router.push(`/cookbooks/${cookbook.id}`)
</script>

<template>
  <div class="p-4 md:p-6">
    <div class="flex items-center justify-between gap-3">
      <div class="flex min-w-0 items-baseline gap-2">
        <h1 class="text-2xl font-semibold">Cookbooks</h1>
        <span v-if="cookbooks" class="text-lg text-ink-muted" data-cookbooks-count>{{ cookbooks.length }}</span>
      </div>
      <AppButton label="New cookbook" data-new-cookbook @click="creating = true" />
    </div>
    <AppAlert v-if="notice" tone="good" class="mt-4 sm:max-w-xl" data-cookbook-notice>{{ notice }}</AppAlert>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading cookbooks…</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your cookbooks" data-cookbooks-failed>{{ failure ? failureMessage(failure) : '' }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <ul v-else-if="cookbooks?.length" class="mt-4 grid grid-cols-[repeat(auto-fill,minmax(16rem,1fr))] gap-3" data-cookbook-list>
      <li v-for="cookbook in cookbooks" :key="cookbook.id">
        <CookbookTile :to="`/cookbooks/${cookbook.id}`" :name="cookbook.name" :count="recipeCount(cookbook.recipeCount)" :new-count="activity.countOf(cookbook.id)" data-cookbook-row />
      </li>
    </ul>

    <section v-if="shared?.length" class="mt-8" aria-labelledby="shared-with-you">
      <h2 id="shared-with-you" class="text-xl font-semibold">Shared with you</h2>
      <ul class="mt-3 grid grid-cols-[repeat(auto-fill,minmax(16rem,1fr))] gap-3" data-shared-cookbook-list>
        <li v-for="cookbook in shared" :key="cookbook.id">
          <CookbookTile
            :to="`/cookbooks/shared/${cookbook.id}`"
            :name="cookbook.name"
            :count="recipeCount(cookbook.recipeCount)"
            :from="cookbook.householdName"
            :new-count="activity.countOf(cookbook.id)"
            data-shared-cookbook
          />
        </li>
      </ul>
    </section>

    <CookbookFormDialog v-model:open="creating" @saved="created" />
  </div>
</template>
