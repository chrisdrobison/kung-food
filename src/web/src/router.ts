import { createRouter, createWebHistory } from 'vue-router'

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', name: 'home', component: () => import('./pages/HomePage.vue') },
    { path: '/about', name: 'about', component: () => import('./pages/AboutPage.vue') },
    ...(import.meta.env.DEV
      ? [{ path: '/ui', name: 'ui-gallery', component: () => import('./pages/UiGalleryPage.vue') }]
      : []),
  ],
})
