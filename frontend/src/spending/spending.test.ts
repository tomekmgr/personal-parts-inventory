import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { Spending, SpendingEntry } from '../api'
import { createAppRouter } from '../router'

const entry = (id: string, date: string, amount: number, changes: Partial<SpendingEntry> = {}): SpendingEntry => ({
  id, date, amount, name: `Thing ${id}`, currency: 'PLN', purchase: null, ...changes,
})
const capacitors = entry('c', '2026-03-02', 2, { name: 'Capacitor', purchase: { partId: '7', quantity: 100, unitPrice: 0.02 } })

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200 })
const requests = (method: string) =>
  fetchMock.mock.calls
    .filter(([, init]) => (init?.method ?? 'GET') === method)
    .map(([url, init]) => [url, init?.body ? JSON.parse(init.body as string) : undefined])

async function open(spending: Partial<Spending>) {
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method) return new Response(null, { status: 204 })
    if (url === '/api/settings/prices') return json({ includeVat: true, vatRate: null })
    return json({ years: [2026, 2025], year: 2026, totals: [{ amount: 62, currency: 'PLN' }], entries: [], ...spending })
  })
  const router = createAppRouter(createMemoryHistory())
  await router.push('/spending')
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return { page, labelled: (label: string) => page.find(`[aria-label="${label}"]`) }
}

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
  // jsdom has no dialogs.
  HTMLDialogElement.prototype.showModal = vi.fn()
  HTMLDialogElement.prototype.close = vi.fn()
})
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

test('adds up each month and changes the year', async () => {
  const { page } = await open({
    entries: [capacitors, entry('a', '2026-03-01', 50), entry('b', '2026-01-31', 10), entry('e', '2026-01-01', 3, { currency: 'EUR' })],
  })

  expect(page.text()).toContain('Spent in 2026: 62.00 PLN')
  const months = page.findAll('details.month')
  expect(months.map((m) => m.find('summary .muted').text())).toEqual(['52.00 PLN', '3.00 EUR + 10.00 PLN'])
  expect(months[0]!.text()).toContain('100 × 0.02 PLN')
  expect(months[0]!.find('a').attributes('href')).toBe('/parts/7')

  await page.find('.year select').setValue('2025')
  await flushPromises()
  expect(requests('GET').at(-1)![0]).toBe('/api/spending?year=2025')
})

test('adds spending and shows its year', async () => {
  const { page } = await open({})
  const [date, name, amount, currency] = page.findAll('form.expense input')
  expect((currency!.element as HTMLInputElement).value).toBe('PLN')
  await date!.setValue('2025-12-31')
  await name!.setValue('Drill')
  await amount!.setValue(120.5)
  await page.find('form.expense').trigger('submit')
  await flushPromises()

  expect(requests('POST')).toEqual([
    ['/api/spending/expenses', { date: '2025-12-31', name: 'Drill', amount: 120.5, currency: 'PLN' }],
  ])
  expect(requests('GET').at(-1)![0]).toBe('/api/spending?year=2025')
  expect((name!.element as HTMLInputElement).value).toBe('')
})

test('changes only the date of a purchase, and everything of other spending', async () => {
  const { page, labelled } = await open({ entries: [capacitors, entry('a', '2026-03-01', 50)] })
  const form = () => page.find('dialog form')

  await labelled('Edit Capacitor').trigger('click')
  expect(form().findAll('input')).toHaveLength(1)
  await form().find('input').setValue('2026-02-01')
  await form().trigger('submit')
  await flushPromises()
  await labelled('Edit Thing a').trigger('click')
  await form().findAll('input')[2]!.setValue(45)
  await form().trigger('submit')
  await flushPromises()
  expect(requests('PUT')).toEqual([
    ['/api/spending/purchases/c', { date: '2026-02-01' }],
    ['/api/spending/expenses/a', { date: '2026-03-01', name: 'Thing a', amount: 45, currency: 'PLN' }],
  ])

  await labelled('Remove Capacitor').trigger('click')
  expect(page.text()).toContain('The pieces stay in stock')
  await page.findAll('button').find((b) => b.text() === 'Remove spending')!.trigger('click')
  await flushPromises()
  expect(requests('DELETE')).toEqual([['/api/spending/purchases/c', undefined]])
})
