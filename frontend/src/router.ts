import { createRouter, createWebHistory, type RouterHistory } from 'vue-router'
import PartFormPage from './parts/PartFormPage.vue'
import PartsPage from './parts/PartsPage.vue'

export function createAppRouter(history: RouterHistory = createWebHistory()) {
  return createRouter({
    history,
    routes: [
      { path: '/', redirect: '/parts' },
      { path: '/parts', component: PartsPage },
      { path: '/parts/new', component: PartFormPage },
      { path: '/parts/:id', component: PartFormPage, props: true },
      { path: '/:path(.*)*', redirect: '/parts' },
    ],
  })
}
