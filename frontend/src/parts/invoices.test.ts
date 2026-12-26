import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { InvoiceItemToAdd, ReadInvoices } from '../api'
import { createAppRouter } from '../router'
import { readInvoiceFile, withoutVat } from './invoices'

const header =
  '"Invoice number";"KSeFID";"Item no.";"Order number";"TME Symbol";"customer symbol";"Ordered quantity";"Unit";"Gross price";"Gross item value";"Currency";"Date of issue";"Term of payment";"Payment method";"Delivery method";"Parcel number";"Bill of lading number";"Bill of lading date";"Manufacturer";"Manufacturer part number";"Short product description"'
const line = (invoice: string, item: number, sku: string, quantity: string, price: string, issued = '2026-01-10', description = 'Resistor') =>
  `"${invoice}";"";"${item}";"5${invoice}";"${sku}";"";"${quantity}";"pcs";"${price}";"1,00";"PLN";"${issued}";"${issued}";"Card";"";"";"";"";"ACME";"${sku}-M";"${description}"`
const file = (...lines: string[]) => [header, ...lines].join('\r\n') + '\r\n'

const found = (changes: Partial<ReadInvoices['items'][number]> = {}) => ({
  existing: null,
  newPart: { name: 'Resistor', manufacturerPartNumber: 'M', manufacturer: 'ACME', vendors: [] },
  addedBefore: false,
  boughtOn: null,
  scanned: 0,
  ...changes,
})
const existing = {
  id: '7', name: 'Old part', quantityInStock: 5, location: 'Box 1', averageCost: 1, costCurrency: 'PLN', createdAt: '2026-01-05T08:00:00Z', vendors: [],
}

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200 })
const bodyOf = (path: string) => JSON.parse(fetchMock.mock.calls.find(([url]) => url === path)![1]!.body as string)
const sent = (path: string) => bodyOf(path).items

async function open(text: string, items: unknown[] = [], prices = { includeVat: true, vatRate: null as number | null }, costsAddedBefore: boolean[] = []) {
  fetchMock.mockImplementation(async (url) => {
    if (url === '/api/invoices/read') return json({ items, costsAddedBefore, problem: null })
    if (url === '/api/invoices/dates') return new Response(null, { status: 204 })
    if (url === '/api/invoices') return json([])
    if (url === '/api/settings/prices') return json(prices)
    return json({ items: [], page: 1, total: 0 })
  })
  const router = createAppRouter(createMemoryHistory())
  await router.push('/parts/invoices')
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  const input = page.find('input[type=file]')
  Object.defineProperty(input.element, 'files', { value: [{ text: async () => text }] })
  await input.trigger('change')
  await flushPromises()
  const labelled = (label: string) => page.find(`[aria-label="${label}"]`)
  return { page, router, labelled, checked: (label: string) => (labelled(label).element as HTMLInputElement).checked }
}

beforeEach(() => vi.stubGlobal('fetch', fetchMock))
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
  localStorage.clear()
  document.body.innerHTML = ''
})

test('reads the lines of a file, with quotes that TME does not escape', () => {
  const lines = readInvoiceFile(
    '\uFEFF' +
      file(
        line('1', 1, 'OLED', '33', '13,49310', '2026-01-10', 'Display: OLED; 0.91"; 128x32; white'),
        line('1', 2, 'DELIVERY_AUTO', '1', '17,10000'),
        line('2', 1, 'WIRE', '1,5', '1 234,50'),
        line('3', 1, 'RETURNED', '-5', '1,00'),
      ),
  )!
  expect(lines.map((l) => [l.sku, l.quantity, l.grossPrice])).toEqual([
    ['OLED', 33, 13.4931],
    ['DELIVERY_AUTO', 1, 17.1],
    ['WIRE', null, 1234.5],
  ])
  expect(lines.map((l) => l.isDelivery)).toEqual([false, true, false])
  expect(lines[0]).toMatchObject({
    invoiceNumber: '1', itemNumber: '1', orderNumber: '51', manufacturerPartNumber: 'OLED-M', manufacturer: 'ACME',
    currency: 'PLN', issued: '2026-01-10', description: 'Display: OLED; 0.91"; 128x32; white',
  })
})

test('refuses other files', () => {
  expect(readInvoiceFile('Reference;Qty\nC1;1')).toBeNull()
  expect(readInvoiceFile('')).toBeNull()
})

test('takes VAT off', () => {
  expect(withoutVat(1.23, 23)).toBe(1)
  expect(withoutVat(0.03954, 0)).toBe(0.03954)
})

test('adds the chosen items with prices without VAT', async () => {
  const { page, router, labelled } = await open(file(line('1', 1, 'A', '100', '1,23'), line('2', 1, 'B', '20', '2,00', '2026-02-01')), [
    found(),
    found(),
  ], { includeVat: false, vatRate: 23 })
  expect(page.findAll('th[scope=rowgroup]').map((h) => h.text().slice(0, 9))).toEqual(['Invoice 2', 'Invoice 1'])
  await labelled('Add everything on invoice 2').setValue(false)
  expect(page.text()).toContain('23% off')
  await labelled('Pieces of A to add').setValue(95)
  await labelled('Location of A').setValue(' Drawer 3 ')
  expect(page.find('button[type=submit]').text()).toBe('Add 1 item to stock')
  await page.find('form').trigger('submit')
  await flushPromises()

  const [added, ...rest] = sent('/api/invoices') as InvoiceItemToAdd[]
  expect(rest).toEqual([])
  expect(added).toMatchObject({
    item: { invoiceNumber: '1', itemNumber: '1', orderNumber: '51', sku: 'A' },
    partId: null, newPart: { name: 'Resistor' }, quantity: 95, location: 'Drawer 3', unitPrice: 1, currency: 'PLN',
    // All 100 were paid for, on the day of the invoice.
    paidQuantity: 100, issuedOn: '2026-01-10',
  })
  expect(router.currentRoute.value.path).toBe('/parts')
})

test('leaves out imported items, and does not tick what may be in stock already', async () => {
  const { page, checked, labelled } = await open(
    file(
      line('1', 1, 'DONE', '10', '1,00'),
      line('1', 2, 'SCANNED', '100', '1,00'),
      line('1', 3, 'NEWER', '10', '1,00', '2026-01-10'),
      line('2', 1, 'OLDER', '10', '1,00', '2026-01-02'),
    ),
    [
      found({ addedBefore: true }),
      found({ scanned: 40 }),
      found({ existing: existing as never, newPart: null }),
      found({ existing: existing as never, newPart: null }),
    ],
  )
  expect(page.text()).toContain('1 item of this file is left out')
  expect(labelled('Add DONE').exists()).toBe(false)
  expect([checked('Add SCANNED'), checked('Add NEWER'), checked('Add OLDER')]).toEqual([false, true, false])
  expect((labelled('Pieces of SCANNED to add').element as HTMLInputElement).value).toBe('60')
  expect((labelled('Location of NEWER').element as HTMLInputElement).value).toBe('Box 1')
})

test('estimates the cost if the part has one in another currency', async () => {
  const { page } = await open(file(line('1', 1, 'A', '10', '1,00')), [
    found({ existing: { ...existing, costCurrency: 'EUR' } as never, newPart: null }),
  ])
  expect(page.text()).toContain('Estimate, cost is in EUR')
  await page.find('form').trigger('submit')
  await flushPromises()
  expect(sent('/api/invoices')[0]).toMatchObject({ partId: '7', unitPrice: null, currency: null })
})

test('keeps the prices with VAT if the user works with those', async () => {
  const { page } = await open(file(line('1', 1, 'A', '10', '1,23')), [found()])
  expect(page.text()).toContain('Prices are with VAT')
  await page.find('form').trigger('submit')
  await flushPromises()
  expect(sent('/api/invoices')[0]).toMatchObject({ unitPrice: 1.23, currency: 'PLN' })
})

test('adds the delivery to the spending, unless it was added or nothing else on the invoice counts', async () => {
  const { page, checked, labelled } = await open(
    file(
      line('1', 1, 'A', '10', '1,00'), line('1', 2, 'DELIVERY_AUTO', '1', '17,10'),
      line('2', 1, 'OLDER', '10', '1,00', '2026-01-02'), line('2', 2, 'DELIVERY_AUTO', '1', '15,00', '2026-01-02'),
      line('3', 1, 'DONE', '10', '1,00'), line('3', 2, 'DELIVERY_AUTO', '1', '16,00'),
      line('4', 1, 'DELIVERY_AUTO', '1', '14,00'),
    ),
    [found(), found({ existing: existing as never, newPart: null }), found({ addedBefore: true, boughtOn: '2026-01-10' })],
    undefined,
    [false, false, false, true],
  )
  const delivery = (invoice: number) => `Add the delivery of invoice ${invoice}`
  expect([checked(delivery(1)), checked(delivery(2)), checked(delivery(3))]).toEqual([true, false, true])
  expect(labelled(delivery(4)).exists()).toBe(false)
  expect(page.text()).not.toContain('Use the dates of the invoices')
  expect(page.find('button[type=submit]').text()).toBe('Add 1 item to stock and 2 delivery costs')

  await labelled('Add A').setValue(false)
  await labelled(delivery(1)).setValue(false)
  expect(page.find('button[type=submit]').text()).toBe('Add 1 delivery cost')
  await page.find('form').trigger('submit')
  await flushPromises()
  expect(bodyOf('/api/invoices')).toMatchObject({
    items: [],
    costs: [{ invoiceNumber: '3', itemNumber: '2', name: 'Delivery, TME invoice 3', amount: 16, currency: 'PLN', issuedOn: '2026-01-10' }],
  })
})

test('gives items that were imported before the date of their invoice', async () => {
  const { page } = await open(file(line('1', 1, 'A', '10', '1,00'), line('1', 2, 'B', '10', '1,00')), [
    found({ addedBefore: true, boughtOn: '2026-03-01' }),
    found({ addedBefore: true, boughtOn: '2026-01-10' }),
  ])
  expect(page.text()).toContain('1 item that you imported before counts as bought on another day')
  await page.findAll('button').find((b) => b.text() === 'Use the dates of the invoices')!.trigger('click')
  await flushPromises()
  expect(sent('/api/invoices/dates')).toEqual([{ invoiceNumber: '1', itemNumber: '1', issuedOn: '2026-01-10' }])
  expect(page.text()).toContain('have the dates of their invoices now')
})

test('explains that a file is not from the invoice list', async () => {
  const { page } = await open('Reference;Qty')
  expect(page.find('[role=alert]').text()).toContain('English')
})
