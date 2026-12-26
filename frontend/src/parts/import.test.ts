import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import { createAppRouter } from '../router'
import type { PartInput, PartLookup } from '../api'
import { readPartList } from './partList'

const part = (number: string, sku = number): PartInput => ({
  name: `Part ${number}`,
  manufacturerPartNumber: number,
  manufacturer: 'SAMSUNG',
  category: 'Capacitors',
  package: null,
  location: null,
  notes: null,
  quantityInStock: null as unknown as number,
  averageCost: null,
  costCurrency: null,
  vendors: [{ vendorName: 'TME', sku, url: null, unitPrice: 0.0123, currency: 'EUR' }],
})

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const sent = (path: string) =>
  JSON.parse(fetchMock.mock.calls.find(([url]) => url === path)![1]!.body as string)

function serve(lookup: () => Response, imported: () => Response = () => json([])) {
  fetchMock.mockImplementation(async (url) => {
    if (url === '/api/parts/lookup') return lookup()
    if (url === '/api/parts/import') return imported()
    if (url === '/api/settings/vendor-keys/TME') return json({ isSet: true, tokenEnd: null, updatedAt: null })
    return json({ items: [], page: 1, total: 0 })
  })
}

async function lookUp(list: string) {
  const router = createAppRouter(createMemoryHistory())
  await router.push('/parts/import')
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await page.find('textarea').setValue(list)
  await page.find('form').trigger('submit')
  await flushPromises()
  const labelled = (label: string) => page.find(`[aria-label="${label}"]`)
  const save = async () => {
    await page.findAll('form')[1]!.trigger('submit')
    await flushPromises()
  }
  return { page, router, labelled, save }
}

beforeEach(() => vi.stubGlobal('fetch', fetchMock))
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

test('reads numbers and quantities from a pasted list', () => {
  expect(readPartList('A1 100\r\nB2\n\n  C3;5 \nD4, 7\nBC847B,215\nE5\t9\na1 20')).toEqual([
    { number: 'A1', quantity: 120 },
    { number: 'B2', quantity: null },
    { number: 'C3', quantity: 5 },
    { number: 'D4', quantity: 7 },
    { number: 'BC847B,215', quantity: null },
    { number: 'E5', quantity: 9 },
  ])
})

test('imports the selected parts with the quantity and location', async () => {
  const lookup: PartLookup[] = [
    { number: 'A1', matches: [{ part: part('A1'), existingPartId: null }] },
    { number: 'B2', matches: [{ part: part('B2'), existingPartId: null }] },
    { number: 'C3', matches: [{ part: part('C3'), existingPartId: '9' }] },
    { number: 'D4', matches: [] },
  ]
  serve(() => json(lookup))
  const { page, router, labelled, save } = await lookUp('A1 100\nB2 5\nC3 1\nD4')

  expect(sent('/api/parts/lookup')).toEqual({ vendor: 'TME', numbers: ['A1', 'B2', 'C3', 'D4'] })
  expect(page.find('.notice').text()).toContain('D4')
  expect(page.text()).toContain('Already in your inventory')
  expect(page.text()).toContain('Import 2 parts')

  await labelled('Location of A1').setValue(' Drawer 3 ')
  await labelled('Price paid for one A1, in EUR').setValue('0.01')
  await labelled('Import B2').setValue(false)
  await save()

  expect(sent('/api/parts/import')).toEqual({
    parts: [{ ...part('A1'), quantityInStock: 100, location: 'Drawer 3', averageCost: 0.01, costCurrency: 'EUR' }],
  })
  expect(router.currentRoute.value.path).toBe('/parts')
})

test('imports the product chosen from several matches', async () => {
  serve(() =>
    json([
      {
        number: 'A1',
        matches: [
          { part: part('A1', 'A1-CUT'), existingPartId: null },
          { part: part('A1', 'A1-REEL'), existingPartId: null },
        ],
      },
    ]),
  )
  const { labelled, save } = await lookUp('A1')

  await labelled('Product for A1').setValue(1)
  await save()

  expect(sent('/api/parts/import').parts[0].vendors[0].sku).toBe('A1-REEL')
})

test('saves the TME key and forgets what was typed', async () => {
  let isSet = false
  fetchMock.mockImplementation(async (url, init) => {
    if (url === '/api/settings/prices') return json({ includeVat: true, vatRate: null })
    if (init?.method === 'PUT') isSet = true
    return json({ isSet, tokenEnd: isSet ? '1234' : null, updatedAt: null })
  })
  const router = createAppRouter(createMemoryHistory())
  await router.push('/settings')
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  expect(page.text()).toContain('No key saved yet')

  const [token, secret] = page.findAll('input')
  await token!.setValue('token-1234')
  await secret!.setValue('secret')
  await page.find('form').trigger('submit')
  await flushPromises()

  const put = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')!
  expect(JSON.parse(put[1]!.body as string)).toEqual({ token: 'token-1234', secret: 'secret' })
  expect(page.text()).toContain('ends in 1234')
  expect(token!.element.value + secret!.element.value).toBe('')
})

test('switches to prices without VAT, then updates those from TME', async () => {
  let prices = { includeVat: true, vatRate: null }
  fetchMock.mockImplementation(async (url, init) => {
    if (url === '/api/vendors/TME/prices') return json({ updated: 12, notFound: 1 })
    if (url !== '/api/settings/prices') return json({ isSet: true, tokenEnd: null, updatedAt: null })
    if (init?.method === 'PUT') prices = JSON.parse(init.body as string)
    return json(prices)
  })
  const router = createAppRouter(createMemoryHistory())
  await router.push('/settings')
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  const update = page.findAll('button').find((b) => b.text().startsWith('Update TME prices'))!
  expect(page.find('.vat').exists()).toBe(false)

  await page.findAll('input[type=radio]')[1]!.setValue(true)
  await page.find('.vat input').setValue(23)
  // The server still converts to prices with VAT, so updating now would fetch the wrong ones.
  expect(update.attributes('disabled')).toBeDefined()
  await page.findAll('form')[1]!.trigger('submit')
  await flushPromises()
  expect(prices).toEqual({ includeVat: false, vatRate: 23 })

  await update.trigger('click')
  await flushPromises()
  expect(page.text()).toContain('Updated 12 prices. 1 stayed the same')
})

test('shows why a lookup failed and keeps the list', async () => {
  serve(() => json({ errors: { Key: ['The app has no TME key yet.'] } }, 409))
  const { page } = await lookUp('A1')

  expect(page.find('[role=alert]').text()).toBe('The app has no TME key yet.')
  expect(page.find('textarea').element.value).toBe('A1')
})
