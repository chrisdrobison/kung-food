import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import { restoreScrollPosition } from './restoreScrollPosition'

export const routes: RouteRecordRaw[] = [
  { path: '/sign-in', name: 'sign-in', component: () => import('./pages/SignInPage.vue'), meta: { public: true } },
  { path: '/register', name: 'register', component: () => import('./pages/RegisterPage.vue'), meta: { public: true } },
  { path: '/households/join', name: 'household-join', component: () => import('./pages/HouseholdJoinPage.vue'), meta: { public: true } },
  {
    path: '/forgot-password',
    name: 'forgot-password',
    component: () => import('./pages/ForgotPasswordPage.vue'),
    meta: { public: true },
  },
  {
    path: '/reset-password',
    name: 'reset-password',
    component: () => import('./pages/ResetPasswordPage.vue'),
    meta: { public: true },
  },
  { path: '/welcome', name: 'welcome', component: () => import('./pages/WelcomePage.vue'), meta: { fullscreen: true } },
  { path: '/', name: 'tonight', component: () => import('./pages/TonightPage.vue') },
  { path: '/recipes', name: 'recipes', component: () => import('./pages/RecipesPage.vue') },
  { path: '/recipes/new', name: 'recipe-new', component: () => import('./pages/RecipeNewPage.vue') },
  {
    path: '/recipes/import/from-browser',
    name: 'import-from-browser',
    component: () => import('./pages/ImportFromBrowserPage.vue'),
  },
  { path: '/recipes/import', name: 'import-start', component: () => import('./pages/ImportStartPage.vue') },
  { path: '/recipes/import/:importId', name: 'import', component: () => import('./pages/ImportPage.vue'), props: true },
  { path: '/recipes/:recipeId', name: 'recipe', component: () => import('./pages/RecipePage.vue') },
  {
    path: '/recipes/:recipeId/cook',
    name: 'recipe-cook',
    component: () => import('./pages/RecipeCookPage.vue'),
    meta: { fullscreen: true },
  },
  { path: '/recipes/:recipeId/edit', name: 'recipe-edit', component: () => import('./pages/RecipeEditPage.vue'), props: true },
  { path: '/recipes/:recipeId/history', name: 'recipe-history', component: () => import('./pages/RecipeHistoryPage.vue'), props: true },
  { path: '/cookbooks', name: 'cookbooks', component: () => import('./pages/CookbooksPage.vue') },
  { path: '/cookbooks/join', name: 'cookbook-join', component: () => import('./pages/CookbookJoinPage.vue') },
  { path: '/cookbooks/shared/:cookbookId', name: 'shared-cookbook', component: () => import('./pages/SharedCookbookPage.vue') },
  {
    path: '/cookbooks/shared/:cookbookId/recipes/:recipeId',
    name: 'shared-recipe',
    component: () => import('./pages/SharedRecipePage.vue'),
  },
  {
    path: '/cookbooks/shared/:cookbookId/recipes/:recipeId/edit',
    name: 'shared-recipe-edit',
    component: () => import('./pages/SharedRecipeEditPage.vue'),
    props: true,
  },
  { path: '/cookbooks/:cookbookId', name: 'cookbook', component: () => import('./pages/CookbookPage.vue') },
  { path: '/plan/:week?', name: 'plan', component: () => import('./pages/PlanPage.vue') },
  { path: '/menus', name: 'menus', component: () => import('./pages/MenusPage.vue') },
  { path: '/menus/:menuId', name: 'menu', component: () => import('./pages/MenuPage.vue') },
  {
    path: '/pantry',
    name: 'pantry',
    component: () => import('./pages/PantryPage.vue'),
    meta: { title: 'Pantry', description: 'What the household keeps in each place, and whether it is in stock, low or out.' },
  },
  { path: '/shopping', name: 'shopping', component: () => import('./pages/ShoppingPage.vue') },
  { path: '/list', redirect: '/shopping' },
  { path: '/consent', name: 'consent', component: () => import('./pages/OAuthConsentPage.vue'), meta: { fullscreen: true } },
  { path: '/account', name: 'account', component: () => import('./pages/AccountPage.vue') },
  { path: '/status', name: 'status', component: () => import('./pages/HomePage.vue') },
  { path: '/about', name: 'about', component: () => import('./pages/AboutPage.vue') },
  {
    path: '/admin',
    component: () => import('./layout/AdminLayout.vue'),
    meta: { admin: true },
    children: [
      { path: '', name: 'admin-overview', component: () => import('./pages/AdminOverviewPage.vue') },
      { path: 'accounts', name: 'admin-accounts', component: () => import('./pages/AdminAccountsPage.vue') },
      { path: 'households', name: 'admin-households', component: () => import('./pages/AdminHouseholdsPage.vue') },
      { path: 'sign-ups', name: 'admin-sign-ups', component: () => import('./pages/AdminSignUpsPage.vue') },
      { path: 'limits', name: 'admin-limits', component: () => import('./pages/AdminLimitsPage.vue') },
      { path: 'settings', redirect: '/admin/limits' },
      { path: 'activity', name: 'admin-activity', component: () => import('./pages/AdminActivityPage.vue') },
    ],
  },
  ...(import.meta.env.DEV
    ? [{ path: '/ui', name: 'ui-gallery', component: () => import('./pages/UiGalleryPage.vue'), meta: { public: true } }]
    : []),
  { path: '/:pathMatch(.*)*', name: 'not-found', component: () => import('./pages/NotFoundPage.vue'), meta: { public: true } },
]

export const router = createRouter({ history: createWebHistory(), routes, scrollBehavior: restoreScrollPosition })
