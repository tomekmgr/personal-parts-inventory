import { createRouter, createWebHistory, type RouterHistory } from 'vue-router'
import ImportPage from './parts/ImportPage.vue'
import PartFormPage from './parts/PartFormPage.vue'
import PartsPage from './parts/PartsPage.vue'
import SettingsPage from './settings/SettingsPage.vue'

export function createAppRouter(history: RouterHistory = createWebHistory()) {
  return createRouter({
    history,
    routes: [
      { path: '/', redirect: '/parts' },
      { path: '/parts', component: PartsPage },
      { path: '/parts/new', component: PartFormPage },
      { path: '/parts/import', component: ImportPage },
      { path: '/parts/:id', component: PartFormPage, props: true },
      { path: '/settings', component: SettingsPage },
      { path: '/:path(.*)*', redirect: '/parts' },
    ],
  })
}
