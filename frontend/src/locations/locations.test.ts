import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import { createAppRouter } from '../router'
import { locationIn, locationPath } from './address'

const drawCode = vi.hoisted(() => vi.fn<(text: string) => Promise<string>>())
const readPhoto = vi.hoisted(() => vi.fn<() => Promise<string[]>>())
vi.mock('./qrWriter', () => ({ drawCode }))
vi.mock('../scan/qr', () => ({ readPhoto }))

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const part = (id: string, quantityInStock: number) => ({ id, name: `Part ${id}`, quantityInStock, needsCount: false })

async function open(path: string) {
  const router = createAppRouter(createMemoryHistory())
  await router.push(path)
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return { page, router }
}

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
  drawCode.mockResolvedValue('data:,')
})
afterEach(() => {
  fetchMock.mockReset()
  drawCode.mockReset()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

test('finds the location in a label from any address of the app', () => {
  const name = 'Półka 1.2/A & B+C #3'
  expect(locationIn(`https://ppi.example.com${locationPath(name)}`)).toBe(name)
  expect(locationIn(`http://localhost:8080${locationPath(name)}`)).toBe(name)
  expect(locationIn('https://ppi.example.com/location')).toBeNull()
  expect(locationIn('https://www.tme.eu/details/A1?name=x')).toBeNull()
  expect(locationIn('QTY:100 PN:A1 PO:1/3 MFR:WALSIN MPN:A1 https://www.tme.eu/details/A1')).toBeNull()
})

test('prints labels only for the chosen locations', async () => {
  const print = vi.fn()
  vi.stubGlobal('print', print)
  fetchMock.mockResolvedValue(json([{ name: 'Drawer 1', parts: 1 }, { name: 'Drawer 2', parts: 3 }]))
  const { page } = await open('/locations')
  await vi.waitFor(() => expect(page.findAll('.label')).toHaveLength(2))
  expect(drawCode.mock.calls[1]![0]).toBe(`${window.location.origin}/location?name=Drawer+2`)

  await page.find('input[type=checkbox]').setValue(false)
  expect(page.findAll('.label').map((label) => label.text())).toEqual(['Drawer 2'])
  await page.find('.print-options button').trigger('click')
  expect(print).toHaveBeenCalledOnce()
})

test('saves only the parts that were counted', async () => {
  let stock = 10
  fetchMock.mockImplementation(async (_, init) => {
    if (init?.method !== 'PUT') return json({ name: 'Drawer 1', parts: [part('a', stock), part('b', 5)] })
    stock = 0
    return new Response(null, { status: 204 })
  })
  const { page } = await open('/location?name=drawer+1')
  expect(fetchMock.mock.calls[0]![0]).toBe('/api/locations/contents?name=drawer+1')
  expect(page.find('h1').text()).toBe('Drawer 1')
  expect(page.find('form button').attributes('disabled')).toBeDefined()

  await page.find('form input').setValue(0)
  await page.find('form').trigger('submit')
  await flushPromises()

  const [url, init] = fetchMock.mock.calls.find(([, sent]) => sent?.method === 'PUT')!
  expect(url).toBe('/api/parts/counts')
  expect(JSON.parse(init!.body as string)).toEqual({ counts: [{ partId: 'a', quantity: 0 }] })
  expect(page.text()).toContain('Saved the count of 1 part.')
  expect(page.text()).toContain('0 in stock')
  expect((page.find('form input').element as HTMLInputElement).value).toBe('')
})

test('opens the location when its label is scanned', async () => {
  readPhoto.mockResolvedValue([`https://ppi.example.com${locationPath('Drawer 7')}`])
  fetchMock.mockResolvedValue(json({ name: 'Drawer 7', parts: [] }))
  const { page, router } = await open('/scan')
  const input = page.find('input[type=file]')
  Object.defineProperty(input.element, 'files', { value: [new File(['x'], 'label.jpg')] })
  await input.trigger('change')

  await vi.waitFor(() => expect(router.currentRoute.value.fullPath).toBe('/location?name=Drawer+7'))
  await flushPromises()
  expect(page.text()).toContain('Nothing is kept here now')
  expect(fetchMock.mock.calls.map(([url]) => url)).toEqual(['/api/locations/contents?name=Drawer+7'])
})
