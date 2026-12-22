<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRoute, type RouteLocationRaw } from 'vue-router'
import { parseCookbookIdFromAddress } from '@/features/cookbook/cookbookFilter'
import { ENTRIES_SHOWN, formatEntryName, sortByMostUsed, pickTopEntries } from '@/features/recipe/sideBarEntries'
import { buildTagKey, parseTagsFromAddress } from '@/features/recipe/tags'
import { useCookbooksAndTagsStore } from '@/features/recipe/useCookbooksAndTagsStore'
import AppIcon from '@/ui/AppIcon.vue'
import type { AppIconName } from '@/ui/icons'

interface Entry {
  key: string
  name: string
  count: number
  to: RouteLocationRaw
  chosen: boolean
}

const groups = useCookbooksAndTagsStore()
const route = useRoute()
const onList = computed(() => route.path === '/recipes')
const chosenCookbook = computed(() => (onList.value ? parseCookbookIdFromAddress(route.query.cookbook) : null))
const chosenTags = computed(() => new Set(onList.value ? parseTagsFromAddress(route.query.tag).map(buildTagKey) : []))

const cookbookEntries = computed<Entry[]>(() =>
  groups.cookbooks.map((cookbook) => ({
    key: cookbook.id,
    name: cookbook.name,
    count: cookbook.recipeCount,
    to: { path: '/recipes', query: { cookbook: cookbook.id } },
    chosen: chosenCookbook.value === cookbook.id,
  })),
)
const tagEntries = computed<Entry[]>(() =>
  groups.tags.map((tag) => ({
    key: buildTagKey(tag.label),
    name: tag.label,
    count: tag.count,
    to: { path: '/recipes', query: { tag: tag.label } },
    chosen: chosenTags.value.has(buildTagKey(tag.label)),
  })),
)

const expanded = ref({ cookbooks: false, tags: false })
const pickShownEntries = (all: Entry[], open: boolean) => (open ? sortByMostUsed(all) : pickTopEntries(all, (entry) => entry.chosen))

const sections = computed<
  Array<{ id: 'cookbooks' | 'tags'; title: string; icon: AppIconName; all: Entry[]; entries: Entry[]; offline: boolean }>
>(() => [
  {
    id: 'cookbooks' as const,
    title: 'Cookbooks',
    icon: 'lucide:book' as const,
    all: cookbookEntries.value,
    entries: pickShownEntries(cookbookEntries.value, expanded.value.cookbooks),
    offline: groups.cookbooksOffline,
  },
  {
    id: 'tags' as const,
    title: 'Tags',
    icon: 'lucide:hash' as const,
    all: tagEntries.value,
    entries: pickShownEntries(tagEntries.value, expanded.value.tags),
    offline: false,
  },
].filter((section) => section.all.length > 0 || section.offline))
</script>

<template>
  <div class="space-y-4">
    <section v-for="section in sections" :key="section.id" :data-side-group="section.id">
      <p :id="`side-${section.id}`" class="px-3 pb-1 text-xs font-medium text-ink-muted">{{ section.title }}</p>
      <p v-if="section.offline" class="px-3 text-sm text-ink-muted" data-cookbooks-offline>Cookbooks need a connection.</p>
      <ul v-else :aria-labelledby="`side-${section.id}`" class="space-y-0.5">
        <li v-for="entry in section.entries" :key="entry.key">
          <RouterLink v-slot="{ href, navigate }" :to="entry.to" custom>
            <a
              :href="href"
              :aria-current="entry.chosen ? 'true' : undefined"
              :aria-label="formatEntryName(entry.name, entry.count)"
              data-side-entry
              class="flex min-h-(--kf-chip) pointer-coarse:min-h-(--kf-target) items-center gap-3 rounded-lg px-3 py-1 text-sm no-underline"
              :class="entry.chosen ? 'bg-accent-soft font-semibold text-accent-soft-ink' : 'text-ink-muted hover:bg-sunken hover:text-ink'"
              @click="navigate"
            >
              <AppIcon :name="section.icon" class="size-4 shrink-0" />
              <span class="min-w-0 flex-1 truncate">{{ entry.name }}</span>
              <span class="tabular-nums" aria-hidden="true">{{ entry.count }}</span>
            </a>
          </RouterLink>
        </li>
      </ul>
      <button
        v-if="!section.offline && section.all.length > ENTRIES_SHOWN"
        type="button"
        class="kf-hit mt-0.5 min-h-(--kf-target) rounded-lg px-3 text-left text-sm text-ink-muted hover:text-ink"
        :aria-expanded="expanded[section.id]"
        data-side-more
        @click="expanded[section.id] = !expanded[section.id]"
      >
        {{ expanded[section.id] ? 'Show fewer' : `Show all ${section.all.length}` }}
      </button>
    </section>
  </div>
</template>
