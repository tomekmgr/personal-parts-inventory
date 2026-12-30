import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { Cost, FinishedBoard, Sale, Sales } from '../api'
import { createAppRouter } from '../router'

const money = (amount: number) => [{ amount, currency: 'PLN' }]
const cost = (amount: number, withoutPrice = 0): Cost => ({ totals: money(amount), isEstimated: false, withoutPrice })
const board = (id: string, changes: Partial<FinishedBoard> = {}): FinishedBoard => ({
  id, projectId: 'p', projectName: 'Altimeter', runId: null, boardNumber: null, finishedOn: '2026-01-02', cost: cost(20), left: null, ...changes,
})
const sale = (id: string, changes: Partial<Sale> = {}): Sale => ({
  id, projectId: 'p', projectName: 'Altimeter', soldOn: '2026-02-03', quantity: 2, unitPrice: 60, currency: 'PLN', fee: 10, note: 'Ann',
  cost: cost(40), profit: money(70), ...changes,
})

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200 })
const changes = () =>
  fetchMock.mock.calls
    .filter(([, init]) => init?.method)
    .map(([url, init]) => [init!.method, url, init!.body ? JSON.parse(init!.body as string) : undefined])

async function open(path: string, boards: FinishedBoard[], entries: Sale[] = []) {
  const sales: Sales = {
    years: entries.length ? [2026] : [], year: 2026, boards: 3, income: money(150), fees: money(10), cost: cost(60), profit: money(80), entries,
  }
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method) return new Response(null, { status: 204 })
    if (url === '/api/finished-boards') return json(boards)
    if (String(url).startsWith('/api/sales')) return json(sales)
    if (url === '/api/settings/prices') return json({ includeVat: true, vatRate: null })
    if (url === '/api/projects')
      return json([{ id: 'p', name: 'Altimeter', sellPrice: { amount: 60, currency: 'PLN' } }, { id: 'q', name: 'Badge', sellPrice: null }])
    throw new Error(`Unexpected request: ${url}`)
  })
  const router = createAppRouter(createMemoryHistory())
  await router.push(path)
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return page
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

test('sells boards of the project that was asked for, at its sell price', async () => {
  const page = await open('/sales?project=p', [
    board('a'), board('b'), board('c', { left: { date: '2026-01-03', reason: 'Broken', note: null } }),
  ])
  const form = page.find('form.sale')
  expect(form.find('select').text()).toContain('Altimeter (2 in stock)')
  const [soldOn, quantity, price] = form.findAll('input')
  expect((price!.element as HTMLInputElement).value).toBe('60')
  expect(quantity!.attributes('max')).toBe('2')

  await soldOn!.setValue('2026-02-03')
  await quantity!.setValue(2)
  await form.trigger('submit')
  await flushPromises()

  expect(changes()).toEqual([
    ['POST', '/api/sales', {
      projectId: 'p', projectName: 'Altimeter', quantity: 2,
      details: { soldOn: '2026-02-03', unitPrice: 60, currency: 'PLN', fee: null, note: null },
    }],
  ])
})

test('fills in the price of each project, and says so when it has none', async () => {
  const page = await open('/sales', [board('a'), board('b', { projectId: 'q', projectName: 'Badge' })])
  const price = () => (page.findAll('form.sale input')[2]!.element as HTMLInputElement).value

  await page.find('form.sale select').setValue('p')
  expect(price()).toBe('60')
  expect(page.find('.hint').exists()).toBe(false)
  await page.find('form.sale select').setValue('q')
  expect(price()).toBe('')
  expect(page.find('.hint').text()).toContain('Badge has no sell price yet.')
  expect(page.find('.hint a').attributes('href')).toBe('/projects/q?tab=costs')
})

test('sells boards of a deleted project by its name', async () => {
  const page = await open('/sales', [board('a', { projectId: null, projectName: 'Old lamp' })])
  const form = page.find('form.sale')
  await form.find('select').setValue('Old lamp')
  await form.findAll('input')[2]!.setValue(15)
  await form.trigger('submit')
  await flushPromises()

  expect(changes()[0]![2]).toMatchObject({ projectId: null, projectName: 'Old lamp', quantity: 1, details: { unitPrice: 15 } })
})

test('shows what was earned, and corrects and removes a sale', async () => {
  const page = await open('/sales', [], [
    sale('a'), sale('b', { quantity: 1, unitPrice: 15, fee: 0, note: null, cost: cost(20, 1), profit: money(-5) }),
  ])
  expect(page.text()).toContain('There is nothing to sell now.')
  expect(page.find('.sums').text()).toMatch(/Sold3 boards.*150.00 PLN.*Commission, shipping10.00 PLN.*60.00 PLN.*Profit80.00 PLN/)
  expect(page.find('summary').text()).toContain('3 boards, 135.00 PLN')
  const [first, second] = page.findAll('tbody tr')
  expect(first!.text()).toMatch(/2 × 60.00 PLN. Ann.*120.00 PLN.*70.00 PLN.*Cost 40.00 PLN, commission and shipping 10.00 PLN/)
  expect(second!.find('.out').text()).toBe('at most -5.00 PLN')

  await first!.findAll('button')[0]!.trigger('click')
  const form = page.find('dialog form')
  await form.findAll('input')[1]!.setValue(55)
  await form.trigger('submit')
  await flushPromises()
  await page.findAll('tbody tr')[1]!.findAll('button')[1]!.trigger('click')
  await page.find('dialog .danger').trigger('click')
  await flushPromises()

  expect(changes()).toEqual([
    ['PUT', '/api/sales/a', { soldOn: '2026-02-03', unitPrice: 55, currency: 'PLN', fee: 10, note: 'Ann' }],
    ['DELETE', '/api/sales/b', undefined],
  ])
})
