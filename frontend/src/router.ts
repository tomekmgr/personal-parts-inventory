import { createRouter, createWebHistory, type RouterHistory } from 'vue-router'
import AssemblyPage from './assembly/AssemblyPage.vue'
import NewRunPage from './assembly/NewRunPage.vue'
import RunPage from './assembly/RunPage.vue'
import BalancePage from './balance/BalancePage.vue'
import DashboardPage from './dashboard/DashboardPage.vue'
import FinishedPage from './finished/FinishedPage.vue'
import LocationPage from './locations/LocationPage.vue'
import LocationsPage from './locations/LocationsPage.vue'
import ImportPage from './parts/ImportPage.vue'
import InvoicesPage from './parts/InvoicesPage.vue'
import PartFormPage from './parts/PartFormPage.vue'
import PartsPage from './parts/PartsPage.vue'
import PricesPage from './parts/PricesPage.vue'
import ProjectFormPage from './projects/ProjectFormPage.vue'
import ProjectsPage from './projects/ProjectsPage.vue'
import ScanPage from './scan/ScanPage.vue'
import SalesPage from './sales/SalesPage.vue'
import SettingsPage from './settings/SettingsPage.vue'
import SpendingPage from './spending/SpendingPage.vue'

export function createAppRouter(history: RouterHistory = createWebHistory()) {
  return createRouter({
    history,
    routes: [
      { path: '/', component: DashboardPage },
      {
        path: '/parts',
        component: PartsPage,
        props: ({ query }) => ({
          search: String(query.search ?? ''),
          page: Math.max(Math.trunc(Number(query.page)) || 1, 1),
        }),
      },
      { path: '/parts/new', component: PartFormPage },
      { path: '/parts/import', component: ImportPage },
      { path: '/parts/invoices', component: InvoicesPage },
      { path: '/parts/prices', component: PricesPage },
      { path: '/parts/:id', component: PartFormPage, props: true },
      { path: '/locations', component: LocationsPage },
      // Printed on labels, so don't change this address.
      { path: '/location', component: LocationPage, props: ({ query }) => ({ name: String(query.name ?? '') }) },
      { path: '/scan', component: ScanPage },
      { path: '/projects', component: ProjectsPage },
      { path: '/projects/new', component: ProjectFormPage, props: ({ query }) => ({ tab: String(query.tab ?? '') }) },
      {
        path: '/projects/:id',
        component: ProjectFormPage,
        props: ({ params, query }) => ({ id: String(params.id), tab: String(query.tab ?? '') }),
      },
      { path: '/assembly', component: AssemblyPage },
      { path: '/assembly/new', component: NewRunPage },
      { path: '/assembly/:id', component: RunPage, props: true },
      { path: '/finished', component: FinishedPage },
      { path: '/sales', component: SalesPage },
      { path: '/spending', component: SpendingPage },
      { path: '/balance', component: BalancePage },
      { path: '/settings', component: SettingsPage },
      { path: '/:path(.*)*', redirect: '/' },
    ],
  })
}
