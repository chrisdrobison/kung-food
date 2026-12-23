<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import { parseCookbookIdFromAddress } from '@/features/cookbook/cookbookFilter'
import { ENTRIES_SHOWN, formatEntryName, sortByMostUsed, pickTopEntries } from '@/features/recipe/sideBarEntries'
import { useCookbooksAndTagsStore } from '@/features/recipe/useCookbooksAndTagsStore'

const groups = useCookbooksAndTagsStore()
const route = useRoute()
const chosen = computed(() => (route.path === '/recipes' ? parseCookbookIdFromAddress(route.query.cookbook) : null))

const all = computed(() => groups.cookbooks.map((cookbook) => ({ key: cookbook.id, name: cookbook.name, count: cookbook.recipeCount })))
const expanded = ref(false)
const entries = computed(() =>
  expanded.value ? sortByMostUsed(all.value) : pickTopEntries(all.value, (entry) => entry.key === chosen.value),
)
</script>

<template>
  <div>
    <section v-if="all.length > 0 || groups.cookbooksOffline" data-side-group="cookbooks">
      <p id="side-cookbooks" class="px-3 pb-1 text-[0.8125rem] font-semibold text-white">Cookbooks</p>
      <p v-if="groups.cookbooksOffline" class="px-3 text-sm text-bar-muted" data-cookbooks-offline>Cookbooks need a connection.</p>
      <ul v-else aria-labelledby="side-cookbooks" class="space-y-0.5">
        <li v-for="entry in entries" :key="entry.key">
          <RouterLink v-slot="{ href, navigate }" :to="{ path: '/recipes', query: { cookbook: entry.key } }" custom>
            <a
              :href="href"
              :aria-current="entry.key === chosen ? 'true' : undefined"
              :aria-label="formatEntryName(entry.name, entry.count)"
              data-side-entry
              class="flex min-h-(--kf-chip) pointer-coarse:min-h-(--kf-target) items-center gap-3 rounded-[0.625rem] px-3 py-1 text-sm no-underline"
              :class="entry.key === chosen ? 'bg-bar-current font-semibold text-bar-current-ink' : 'text-bar-muted hover:bg-white/10'"
              @click="navigate"
            >
              <span class="min-w-0 flex-1 truncate">{{ entry.name }}</span>
              <span class="tabular-nums" aria-hidden="true">{{ entry.count }}</span>
            </a>
          </RouterLink>
        </li>
      </ul>
      <button
        v-if="!groups.cookbooksOffline && all.length > ENTRIES_SHOWN"
        type="button"
        class="kf-hit mt-0.5 min-h-(--kf-target) rounded-[0.625rem] px-3 text-left text-sm text-bar-muted hover:text-white"
        :aria-expanded="expanded"
        data-side-more
        @click="expanded = !expanded"
      >
        {{ expanded ? 'Show fewer' : `Show all ${all.length}` }}
      </button>
    </section>
  </div>
</template>
