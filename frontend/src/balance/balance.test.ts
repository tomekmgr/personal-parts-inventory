import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { Balance, BalancePeriod, Cost, SalesResult } from '../api'
import { createAppRouter } from '../router'

const money = (amount: number) => (amount ? [{ amount, currency: 'PLN' }] : [])
const cost = (amount: number, withoutPrice = 0): Cost => ({ totals: money(amount), isEstimated: false, withoutPrice })
const result = (changes: Partial<SalesResult> = {}): SalesResult => ({
  boards: 0, income: [], fees: [], cost: cost(0), lost: 0, losses: cost(0), ownUse: cost(0), profit: [], ...changes,
})
const period = (spent: number, earned: number, sales = result(), projects: BalancePeriod['projects'] = []): BalancePeriod => ({
  spent: money(spent), money: money(earned), sales, projects,
})

const sales = result({ boards: 5, income: money(600), fees: money(10), cost: cost(225), lost: 1, losses: cost(45), profit: money(320) })
const balance: Balance = {
  allTime: period(2250, -1660, sales),
  years: [
    {
      year: 2026,
      total: period(250, 340, sales, [{ id: 'p', name: 'Altimeter', sales }, { id: null, name: 'Old lamp', sales: result({ lost: 1, losses: cost(0, 1) }) }]),
      months: [{ month: 3, total: period(0, 590, sales) }, { month: 1, total: period(250, -250) }],
    },
    { year: 2025, total: period(2000, -2000), months: [{ month: 12, total: period(2000, -2000) }] },
  ],
  shelf: { total: cost(2025, 2), parts: cost(0, 2), building: cost(0), finished: cost(2025) },
}

const fetchMock = vi.fn<typeof fetch>()

async function open(body: Balance) {
  fetchMock.mockResolvedValue(new Response(JSON.stringify(body), { status: 200 }))
  const router = createAppRouter(createMemoryHistory())
  await router.push('/balance')
  const page = mount(App, { global: { plugins: [router] } })
  await flushPromises()
  return page
}

beforeEach(() => vi.stubGlobal('fetch', fetchMock))
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
})

test('keeps money, profit and the shelf apart', async () => {
  const page = await open(balance)
  const [earned, profit, shelf] = page.findAll('.card')

  expect(earned!.find('.big').text()).toBe('340.00 PLN')
  expect(earned!.text()).toMatch(/Buyers paid600.00 PLN.*-10.00 PLN.*You spent-250.00 PLN/)
  expect(profit!.find('.big').text()).toBe('320.00 PLN')
  expect(profit!.text()).toMatch(/for 5 boards600.00 PLN.*-225.00 PLN.*Lost: 1 board-45.00 PLN/)
  expect(shelf!.find('.big').text()).toBe('at least 2,025.00 PLN')
  expect(shelf!.text()).toContain('2 parts have no price yet.')

  const [months, projects] = page.findAll('tbody')
  expect(months!.findAll('tr').map((row) => row.find('td').text())).toEqual(['March', 'January'])
  expect(months!.findAll('tr')[1]!.find('.out').text()).toBe('-250.00 PLN')
  expect(projects!.findAll('tr')[0]!.text()).toMatch(/Altimeter5 boards600.00 PLN.*Commission, shipping -10.00 PLN.*225.00 PLN1 board.*45.00 PLN320.00 PLN/)
  expect(projects!.findAll('tr')[1]!.text()).toMatch(/Old lamp.*at most 0/)
})

test('adds up all years', async () => {
  const page = await open(balance)
  await page.find('select').setValue(null)

  expect(page.find('.big').text()).toBe('-1,660.00 PLN')
  expect(page.find('.big').classes()).toContain('out')
  expect(page.findAll('tbody tr').map((row) => row.find('td').text())).toEqual(['2026', '2025'])
})

test('works before anything was bought or sold', async () => {
  const page = await open({ ...balance, allTime: period(0, 0), years: [] })

  expect(page.text()).toContain('Nothing bought or sold yet.')
  expect(page.find('.big').text()).toBe('0')
})
