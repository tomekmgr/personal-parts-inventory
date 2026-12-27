import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import { createAppRouter } from '../router'
import type { Part } from '../api'
import { isEnough } from './units'

const timer: Part = {
  id: '1',
  name: 'NE555 timer',
  manufacturerPartNumber: 'NE555P',
  manufacturer: 'Texas Instruments',
  category: 'IC',
  package: 'DIP-8',
  location: null,
  notes: null,
  quantityInStock: 12,
  packSize: 1,
  unit: null,
  needsCount: false,
  averageCost: null,
  costCurrency: null,
  costIsEstimated: false,
  createdAt: '2026-01-01T00:00:00Z',
  updatedAt: '2026-01-01T00:00:00Z',
  vendors: [
    { vendorId: 'a', vendorName: 'Mouser', sku: '595-NE555P', url: 'https://example.com/ne555p', unitPrice: 0.43, currency: 'EUR' },
    { vendorId: 'b', vendorName: 'TME', sku: null, url: null, unitPrice: null, currency: null },
  ],
  substitutes: [],
}

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const list = (items: Part[], page = 1, total = items.length) => json({ items, page, total })

/** Answers requests by "METHOD /path", ignoring the query. */
function serve(answers: Record<string, () => Response>) {
  fetchMock.mockImplementation(async (url, init) => {
    const key = `${init?.method ?? 'GET'} ${String(url).split('?')[0]}`
    const answer = answers[key] ?? { 'GET /api/vendors': () => json([]), 'GET /api/parts/similar': () => json([]), 'GET /api/settings/prices': () => json({ includeVat: true, vatRate: null }), 'GET /api/parts/1/purchases': () => json([]) }[key]
    if (!answer) throw new Error(`Unexpected request: ${key}`)
    return answer()
  })
}

const sentBody = (method: string) =>
  JSON.parse(fetchMock.mock.calls.find(([, init]) => init?.method === method)![1]!.body as string)

async function open(path: string) {
  const router = createAppRouter(createMemoryHistory())
  await router.push(path)
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  const field = (label: string, nth = 0) =>
    page.findAll('label').filter((l) => l.text() === label)[nth]!.find('input')
  const button = (name: string) => page.findAll('button').find((b) => b.text() === name)!
  return { page, router, field, button }
}

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
  // jsdom has no modal dialogs.
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) { this.open = true }
  Element.prototype.scrollIntoView ??= () => {}
  HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) { this.open = false }
})
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
  localStorage.clear()
})

test('lists parts with their stock and vendors', async () => {
  serve({ 'GET /api/parts': () => list([timer]) })
  const { page } = await open('/parts')

  const row = page.find('tbody tr')
  expect(row.text()).toContain('NE555 timer')
  expect(row.text()).toContain('12')
  expect(row.text()).toContain('Mouser, TME')
  expect(row.find('a[target=_blank]').attributes('href')).toBe('https://example.com/ne555p')
})

test('invites the user to add a part when there are none', async () => {
  serve({ 'GET /api/parts': () => list([]) })
  const { page } = await open('/parts')

  expect(page.text()).toContain('No parts yet')
  expect(page.find('table').exists()).toBe(false)
})

test('says when the server is unreachable', async () => {
  fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))
  const { page } = await open('/parts')

  expect(page.find('[role=alert]').text()).toContain("Can't reach the server")
})

test('turns pages, keeps the place when the page size changes, and starts a search at page 1', async () => {
  serve({
    'GET /api/parts': () => {
      const asked = lastList()
      return list([timer], Number(asked.page), asked.search ? 1 : 130)
    },
  })
  const lastList = () =>
    Object.fromEntries(new URL(String(fetchMock.mock.lastCall![0]), 'http://x').searchParams)
  const { page, router, button } = await open('/parts?page=2')
  expect(lastList()).toEqual({ search: '', page: '2', pageSize: '20' })
  expect(page.find('[role=status]').text()).toBe('130 parts')
  expect(page.find('.pager').text()).toContain('Page 2 of 7')

  await button('Next').trigger('click')
  await flushPromises()
  await button('Next').trigger('click')
  await flushPromises()
  expect(router.currentRoute.value.fullPath).toBe('/parts?page=4')

  // Page 4 of 20 starts at part 61, which is on page 2 of 50.
  await page.find('.pager select').setValue(50)
  await flushPromises()
  expect(lastList()).toEqual({ search: '', page: '2', pageSize: '50' })

  vi.useFakeTimers()
  await page.find('#search').setValue('ne555')
  vi.runAllTimers()
  vi.useRealTimers()
  await flushPromises()
  expect(lastList()).toEqual({ search: 'ne555', page: '1', pageSize: '50' })
  expect(page.find('.pager').exists()).toBe(false)

  // The page size is remembered.
  page.unmount()
  await open('/parts')
  expect(lastList()).toEqual({ search: '', page: '1', pageSize: '50' })
})

test('adds a part with two vendors', async () => {
  serve({ 'POST /api/parts': () => json(timer, 201), 'GET /api/parts': () => list([timer]) })
  const { page, router, field, button } = await open('/parts/new')

  await field('Name').setValue('NE555 timer')
  await field('Quantity in stock').setValue('12')
  await button('Add vendor').trigger('click')
  await field('Vendor').setValue('Mouser')
  await field('Unit price').setValue('0.43')
  await field('Currency').setValue('EUR')
  await button('Add vendor').trigger('click')
  await field('Vendor', 1).setValue('TME')
  await page.find('form').trigger('submit')
  await flushPromises()

  expect(sentBody('POST')).toMatchObject({
    name: 'NE555 timer',
    quantityInStock: 12,
    location: null,
    vendors: [
      { vendorName: 'Mouser', unitPrice: 0.43, currency: 'EUR' },
      { vendorName: 'TME', unitPrice: null, currency: 'EUR' },
    ],
  })
  expect(router.currentRoute.value.path).toBe('/parts')
})

test('edits a part, keeping what was not changed', async () => {
  serve({
    'GET /api/parts/1': () => json(timer),
    'PUT /api/parts/1': () => json(timer),
    'GET /api/parts': () => list([timer]),
  })
  const { page, field } = await open('/parts/1')

  await field('Quantity in stock').setValue('7')
  await page.find('[aria-label="Remove vendor TME"]').trigger('click')
  await page.find('form').trigger('submit')
  await flushPromises()

  const { packSize, unit, id, needsCount, costIsEstimated, createdAt, updatedAt, substitutes, vendors, ...unchanged } = timer
  const { vendorId, ...mouser } = vendors[0]!
  expect(sentBody('PUT')).toEqual({ ...unchanged, quantityInStock: 7, vendors: [mouser] })
})

test('adds bought pieces, and shows the new stock and average cost', async () => {
  const purchases: object[] = []
  serve({
    'GET /api/parts/1': () => json(timer),
    'GET /api/parts/1/purchases': () => json(purchases),
    'POST /api/parts/1/purchases': () => {
      purchases.push({ id: 'a', quantity: 8, unitPrice: 0.3, currency: 'EUR', boughtOn: '2026-01-02' })
      return json({ ...timer, quantityInStock: 20, averageCost: 0.378, costCurrency: 'EUR', costIsEstimated: true })
    },
  })
  const { page, field } = await open('/parts/1')
  expect(page.find('#cost-help').text()).toContain("estimated from the vendor's price: 0.43 EUR")

  await field('Location').setValue('Drawer 9')
  await field('Pieces').setValue(8)
  await field('Price per piece').setValue('0.3')
  await page.find('form.purchase input[type=date]').setValue('2026-01-02')
  await page.find('form.purchase').trigger('submit')
  await flushPromises()

  expect(sentBody('POST')).toEqual({ quantity: 8, unitPrice: 0.3, boughtOn: '2026-01-02', currency: 'EUR' })
  expect(field('Quantity in stock').element.value).toBe('20')
  expect(field('Average cost per piece').element.value).toBe('0.378')
  expect(field('Location').element.value).toBe('Drawer 9')
  expect(page.find('#cost-help').text()).toContain('Partly estimated')
  expect(page.find('[aria-label="Bought before"]').text()).toContain('8 × 0.30 EUR')
})

test('fills empty prices from TME, and saves only what changed', async () => {
  const own = { ...timer, id: '2', name: 'Resistor', averageCost: 0.02, costCurrency: 'PLN' }
  serve({
    'GET /api/parts': () => list([own, timer]),
    'GET /api/vendors/TME/prices': () => json([
      { partId: '1', amount: 0.31, currency: 'EUR' },
      { partId: '2', amount: 9, currency: 'EUR' },
    ]),
    'PUT /api/parts/costs': () => new Response(null, { status: 204 }),
  })
  const { page, button } = await open('/parts/prices')
  const price = (name: string) => page.find<HTMLInputElement>(`[aria-label="Cost of one ${name}"]`)
  // Parts without a price come first.
  expect(page.findAll('tbody a').map((link) => link.text())).toEqual(['NE555 timer', 'Resistor'])
  expect(page.find('tbody tr').text()).toContain('about 0.43 EUR')

  await button('Fill empty prices from TME').trigger('click')
  await flushPromises()
  expect(price('NE555 timer').element.value).toBe('0.31')
  expect(price('Resistor').element.value).toBe('0.02')

  await page.find('form').trigger('submit')
  await flushPromises()
  expect(sentBody('PUT')).toEqual({ costs: [{ partId: '1', amount: 0.31, currency: 'EUR' }] })
})

test('shows why a part could not be saved and keeps the form', async () => {
  serve({ 'POST /api/parts': () => json({ errors: { Name: ['Enter a name.'] } }, 400) })
  const { page, field } = await open('/parts/new')

  await field('Name').setValue(' ')
  await field('Location').setValue('Drawer 3')
  await page.find('form').trigger('submit')
  await flushPromises()

  expect(page.find('[role=alert]').text()).toBe('Enter a name.')
  expect(field('Location').element.value).toBe('Drawer 3')
})

test('removes a part only after confirming', async () => {
  let parts = [timer]
  serve({
    'GET /api/parts': () => list(parts),
    'DELETE /api/parts/1': () => {
      parts = []
      return new Response(null, { status: 204 })
    },
  })
  const { page, button } = await open('/parts')

  await page.find('[aria-label="Remove NE555 timer"]').trigger('click')
  expect(page.find('dialog').text()).toContain('Remove NE555 timer?')
  expect(parts).toHaveLength(1)

  await button('Remove part').trigger('click')
  await flushPromises()
  expect(page.text()).toContain('No parts yet')
})

test('shows substitutes, suggests similar parts, and saves changes right away', async () => {
  const substitute = { id: '2', name: 'NE555 timer', manufacturerPartNumber: 'LM555', location: null, quantityInStock: 5 }
  let substitutes: Part['substitutes'] = []
  const done = (next: Part['substitutes']) => () => {
    substitutes = next
    return new Response(null, { status: 204 })
  }
  serve({
    'GET /api/parts/1': () => json({ ...timer, substitutes }),
    'GET /api/parts/similar': () => json([timer, { ...timer, ...substitute }]),
    'PUT /api/parts/1/substitutes/2': done([substitute]),
    'DELETE /api/parts/2/substitutes': done([]),
  })
  const { page } = await open('/parts/1')
  const rows = () => page.findAll('.substitutes li').map((row) => row.find('button').text())
  expect(rows()).toEqual(['Use as substitute'])

  await page.find('[aria-label="Use LM555 as a substitute"]').trigger('click')
  await flushPromises()
  expect(rows()).toEqual(['Remove'])

  await page.find('[aria-label="LM555 is not a substitute"]').trigger('click')
  await flushPromises()
  expect(rows()).toEqual(['Use as substitute'])
})

test('offers only other parts as a new substitute', async () => {
  const other = (id: string) => ({ ...timer, id, manufacturerPartNumber: `LM${id}` })
  serve({
    'GET /api/parts/1': () => json({ ...timer, substitutes: [other('2')] }),
    'GET /api/parts': () => list([timer, other('2'), other('3')]),
  })
  const { page, button } = await open('/parts/1')

  await button('Add another substitute').trigger('click')
  await flushPromises()

  expect(page.findAll('dialog.picker li').map((item) => item.text())).toEqual(['LM3: NE555 timer12 in stock'])
})

test('itemizes a part, and asks what each piece takes in projects', async () => {
  const strip = { ...timer, quantityInStock: 2, averageCost: 2, costCurrency: 'PLN' }
  const use = { lineId: 'line', projectName: 'Altimeter', references: 'J1', quantity: 1, unitsEach: 1 }
  const itemized = { ...strip, quantityInStock: 74, packSize: 40, unit: 'pins', averageCost: 0.05 }
  serve({
    'GET /api/parts/1': () => json(strip),
    'GET /api/parts/1/uses': () => json([use]),
    'PUT /api/parts/1/itemize': () => json(itemized),
    'DELETE /api/parts/1/itemize': () => json(strip),
  })
  const { page, field, button } = await open('/parts/1')

  await button('Itemize this part').trigger('click')
  await flushPromises()
  await field('One bought piece gives').setValue(40)
  await field('Unit').setValue('pins')
  expect(page.text()).toContain('Altimeter')
  await page.find('[aria-label="pins for each piece in Altimeter J1"]').setValue(6)
  await button('Save itemizing').trigger('submit')
  await flushPromises()

  expect(sentBody('PUT')).toEqual({ packSize: 40, unit: 'pins', uses: [{ lineId: 'line', unitsEach: 6 }] })
  expect(page.text()).toContain('You have 1 whole and one with 34 pins left.')
  expect(field('Quantity in stock (pins)').element.value).toBe('74')
  expect(field('Average cost per unit (pins)').element.value).toBe('0.05')
  expect(page.text()).toContain('Each piece adds 40 pins.')

  await button('Stop itemizing').trigger('click')
  expect(page.text()).toContain('without the one that has 34 pins left')
  await button('Stop itemizing').trigger('click')
  await flushPromises()
  expect(field('Quantity in stock').element.value).toBe('2')
})

test('counts only pieces that can be cut from one strip', () => {
  const strips = (quantityInStock: number) => ({ quantityInStock, packSize: 40 })

  expect(isEnough(strips(80), [{ each: 6, count: 12 }])).toBe(true)
  expect(isEnough(strips(80), [{ each: 6, count: 13 }])).toBe(false)
  expect(isEnough(strips(46), [{ each: 6, count: 7 }])).toBe(true)
  expect(isEnough({ quantityInStock: 10, packSize: 1 }, [{ each: 1, count: 4 }, { each: 1, count: 7 }])).toBe(false)
})
