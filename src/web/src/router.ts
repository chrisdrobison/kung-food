import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'

export const routes: RouteRecordRaw[] = [
  { path: '/', redirect: '/recipes' },
  { path: '/recipes', name: 'recipes', component: () => import('./pages/RecipesPage.vue') },
  { path: '/recipes/:recipeId', name: 'recipe', component: () => import('./pages/RecipePage.vue') },
  {
    path: '/plan',
    name: 'plan',
    component: () => import('./pages/PlaceholderPage.vue'),
    meta: { title: 'Plan', description: 'The week plan will be built here.' },
  },
  {
    path: '/pantry',
    name: 'pantry',
    component: () => import('./pages/PlaceholderPage.vue'),
    meta: { title: 'Pantry', description: 'What the household has in stock will be kept here.' },
  },
  {
    path: '/list',
    name: 'list',
    component: () => import('./pages/PlaceholderPage.vue'),
    meta: { title: 'List', description: 'The shopping list will be built here.' },
  },
  { path: '/status', name: 'status', component: () => import('./pages/HomePage.vue') },
  { path: '/about', name: 'about', component: () => import('./pages/AboutPage.vue') },
  ...(import.meta.env.DEV
    ? [{ path: '/ui', name: 'ui-gallery', component: () => import('./pages/UiGalleryPage.vue') }]
    : []),
]

export const router = createRouter({ history: createWebHistory(), routes })
