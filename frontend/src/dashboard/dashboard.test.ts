import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { Dashboard, DashboardProject, Part } from '../api'
import { createAppRouter } from '../router'

const capacitor: Part = {
  id: 'cap', name: 'Capacitor', manufacturerPartNumber: 'T491', manufacturer: 'KEMET', category: null, package: null,
  location: null, notes: null, quantityInStock: 10, needsCount: false, averageCost: null, costCurrency: null, costIsEstimated: false, createdAt: '', updatedAt: '',
  vendors: [{ vendorId: 'v', vendorName: 'TME', sku: 'T491', url: 'https://example.com/t491', unitPrice: null, currency: null }],
  substitutes: [],
}
const project = (changes: Partial<DashboardProject>): DashboardProject => ({
  id: 'a', name: 'Weather station', plannedQuantity: 0, lines: 2, linesWithoutPart: 0, buildable: 3,
  limitedBy: ['Capacitor'], missing: [], sharedShortage: [], substituted: [], ...changes,
})

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

async function open(answer: () => Dashboard, plan = () => new Response(null, { status: 204 })) {
  fetchMock.mockImplementation(async (url) => (url === '/api/dashboard' ? json(answer()) : plan()))
  const router = createAppRouter(createMemoryHistory())
  await router.push('/')
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return page
}

beforeEach(() => vi.stubGlobal('fetch', fetchMock))
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

test('shows how many can be built and what is not counted', async () => {
  const page = await open(() => ({
    projects: [
      project({ linesWithoutPart: 2 }),
      project({ id: 'b', name: 'Lamp', buildable: null, linesWithoutPart: 1, limitedBy: [] }),
    ],
    toOrder: [],
    similar: [],
  }))

  const [station, lamp] = page.findAll('tbody tr')
  expect(station!.find('strong').text()).toBe('3')
  expect(station!.text()).toContain('2 parts not chosen yet, so not counted')
  expect(station!.text()).toContain('Runs out first: Capacitor.')
  expect(lamp!.text()).toContain('Unknown')
  expect(page.text()).toContain('No plans yet')
})

test('saves a plan and shows what to order for it', async () => {
  let planned = 0
  const page = await open(
    () => ({
      projects: [
        project({
          plannedQuantity: planned,
          missing: planned ? [{ partId: 'cap', name: 'Capacitor', needed: 15, available: 10, missing: 5 }] : [],
        }),
      ],
      toOrder: planned ? [{ part: capacitor, needed: 15, missing: 5, projects: ['Weather station'] }] : [],
      similar: [],
    }),
    () => {
      planned = 5
      return new Response(null, { status: 204 })
    },
  )

  await page.find('input').setValue('5')
  await page.find('input').trigger('change')
  await flushPromises()

  const [url, init] = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')!
  expect(url).toBe('/api/projects/a/plan')
  expect(init!.body).toBe('{"quantity":5}')
  expect(page.find('details').text()).toContain('1 part missing for all 5')
  const order = page.findAll('table')[1]!.find('tbody tr')
  expect(order.find('[data-label="To order"]').text()).toBe('5')
  expect(order.find('[data-label="Vendors"] a').attributes('href')).toBe('https://example.com/t491')
})

test('keeps the number that could not be saved', async () => {
  const page = await open(
    () => ({ projects: [project({})], toOrder: [], similar: [] }),
    () => json({ errors: { Id: ['This project no longer exists.'] } }, 404),
  )

  await page.find('input').setValue('5')
  await page.find('input').trigger('change')
  await flushPromises()

  expect(page.find('[role=alert]').text()).toBe('This project no longer exists.')
  expect(page.find('input').element.value).toBe('5')
})

test('does not send a number that is not valid', async () => {
  const page = await open(() => ({ projects: [project({})], toOrder: [], similar: [] }))

  await page.find('input').setValue('-1')
  await page.find('input').trigger('change')
  await flushPromises()

  expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'PUT')).toHaveLength(0)
})

test('invites the user to create a project when there are none', async () => {
  const page = await open(() => ({ projects: [], toOrder: [], similar: [] }))

  expect(page.text()).toContain('No projects yet')
  expect(page.find('main a').attributes('href')).toBe('/projects/new')
})

test('offers similar parts for what is missing, and counts them after a click', async () => {
  const needed = { id: 'cap', name: '10uF; 16V; X5R', manufacturerPartNumber: 'CL10A', location: null, quantityInStock: 0 }
  const similar = { ...needed, id: 'other', manufacturerPartNumber: '0603X', quantityInStock: 41 }
  let linked = false
  const page = await open(
    () => ({
      projects: [
        project(
          linked
            ? { buildable: 13, substituted: [{ part: needed, substitutes: [similar] }] }
            : { buildable: 0, missing: [{ partId: 'cap', name: needed.name, needed: 3, available: 0, missing: 3 }] },
        ),
      ],
      toOrder: [],
      similar: linked ? [] : [{ missing: needed, similar }],
    }),
    () => {
      linked = true
      return new Response(null, { status: 204 })
    },
  )
  expect(page.text()).toContain('You may already have these')

  await page.find('[aria-label="Use 0603X as a substitute for CL10A"]').trigger('click')
  await flushPromises()

  expect(fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')![0]).toBe('/api/parts/cap/substitutes/other')
  expect(page.text()).not.toContain('You may already have these')
  expect(page.text()).toContain('Counts substitutes for CL10A: 0603X (41 in stock).')
})
