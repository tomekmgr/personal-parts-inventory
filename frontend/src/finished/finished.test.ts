import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { AssemblyRunSummary, Cost, FinishedBoard } from '../api'
import { createAppRouter } from '../router'

const pln = (amount: number): Cost => ({ totals: [{ amount, currency: 'PLN' }], isEstimated: false, withoutPrice: 0 })
const board = (id: string, changes: Partial<FinishedBoard> = {}): FinishedBoard => ({
  id, projectId: 'p', projectName: 'Altimeter', runId: 'r', boardNumber: 1, finishedOn: '2026-01-02', cost: pln(20), left: null, ...changes,
})

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200 })
const changes = () =>
  fetchMock.mock.calls
    .filter(([, init]) => init?.method)
    .map(([url, init]) => [init!.method, url, init!.body ? JSON.parse(init!.body as string) : undefined])

async function open(path: string, boards: FinishedBoard[], runs: AssemblyRunSummary[] = []) {
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method) return new Response(null, { status: 204 })
    if (url === '/api/finished-boards') return json(boards)
    if (url === '/api/assembly-runs') return json(runs)
    if (url === '/api/settings/prices') return json({ includeVat: true, vatRate: null })
    return json({ projects: [{ id: 'p', name: 'Altimeter', boardCost: pln(19.854) }] })
  })
  const router = createAppRouter(createMemoryHistory())
  await router.push(path)
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return { page, button: (label: string) => page.findAll('button').find((b) => (b.attributes('aria-label') ?? b.text()).startsWith(label))! }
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

test('counts what is in stock by project, without what left', async () => {
  const { page } = await open('/finished', [
    board('a'),
    board('b', { boardNumber: 2, cost: pln(22) }),
    board('c', { projectId: null, projectName: 'Old lamp', runId: null, boardNumber: null, cost: { totals: [], isEstimated: false, withoutPrice: 1 } }),
    board('d', { boardNumber: 3, left: { date: '2026-02-03', reason: 'GivenAway', note: 'Ann' } }),
  ])

  expect(page.text()).toContain('3 boards in stock, which cost 42.00 PLN.')
  const [altimeter, lamp, left] = page.findAll('details')
  expect(altimeter!.find('summary').text()).toMatch(/Altimeter\s+2 boards, 42.00 PLN/)
  expect(lamp!.find('tbody').text()).toMatch(/Added by hand.*Unknown/)
  expect(left!.text()).toContain('Given away: Ann')
})

test('takes a board out, puts one back and removes one', async () => {
  const { page, button } = await open('/finished', [
    board('a'), board('d', { left: { date: '2026-02-03', reason: 'Broken', note: null } }),
  ])

  await button('Take out Altimeter, board 1').trigger('click')
  const form = page.find('dialog form')
  await form.find('select').setValue('OwnUse')
  await form.find('input[type=date]').setValue('2026-03-04')
  await form.trigger('submit')
  await flushPromises()
  await button('Put back').trigger('click')
  await flushPromises()
  await button('Remove Altimeter').trigger('click')
  await button('Remove board').trigger('click')
  await flushPromises()

  expect(changes()).toEqual([
    ['PUT', '/api/finished-boards/a/leave', { reason: 'OwnUse', date: '2026-03-04', note: null }],
    ['DELETE', '/api/finished-boards/d/leave', undefined],
    ['DELETE', '/api/finished-boards/a', undefined],
  ])
})

test('adds boards by hand and suggests what they cost', async () => {
  const { page } = await open('/finished', [])
  const form = page.find('form.stock-boards')
  await form.find('select').setValue('p')
  const [quantity, date, cost] = form.findAll('input')
  expect((cost!.element as HTMLInputElement).value).toBe('19.85')
  await quantity!.setValue(3)
  await date!.setValue('2026-01-02')
  await form.trigger('submit')
  await cost!.setValue('')
  await flushPromises()
  await form.trigger('submit')
  await flushPromises()

  const sent = { projectId: 'p', quantity: 3, finishedOn: '2026-01-02', cost: 19.85, currency: 'PLN' }
  expect(changes()).toEqual([
    ['POST', '/api/finished-boards', sent],
    ['POST', '/api/finished-boards', { ...sent, quantity: 1, cost: null, currency: null }],
  ])
})

test('offers to add boards of runs from before', async () => {
  const run = (id: string, notInStock: number): AssemblyRunSummary => ({
    id, projectId: 'p', projectName: id, createdAt: '2026-01-02T00:00:00Z', boards: 3, finished: 2, notInStock, setAside: 1, cost: pln(1), expectedCost: pln(1),
  })
  const { page, button } = await open('/assembly', [], [run('old', 2), run('new', 0)])

  expect(page.findAll('button').filter((b) => b.text() === 'Add to stock')).toHaveLength(1)
  await button('Add the finished boards of old').trigger('click')
  await flushPromises()
  expect(changes()).toEqual([['POST', '/api/assembly-runs/old/finished-boards', undefined]])
})
