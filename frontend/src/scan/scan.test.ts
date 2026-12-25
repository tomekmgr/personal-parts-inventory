import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { ScannedBag } from '../api'
import { createAppRouter } from '../router'

const readPhoto = vi.hoisted(() => vi.fn<() => Promise<string[]>>())
vi.mock('./qr', () => ({ readPhoto }))

const label = 'QTY:100 PN:A1 PO:1/3 MFR:WALSIN MPN:A1'
const scanned = (changes: Partial<ScannedBag> = {}) =>
  ({
    label: { sku: 'A1', manufacturerPartNumber: 'A1', manufacturer: 'WALSIN', orderNumber: '1/3', quantity: 100, url: null },
    existing: null,
    newPart: { name: 'Capacitor', manufacturerPartNumber: 'A1', manufacturer: 'WALSIN', vendors: [] },
    receivedBefore: [],
    price: { amount: 0.0123, currency: 'EUR' },
    problem: null,
    ...changes,
  }) as ScannedBag

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const sent = () =>
  fetchMock.mock.calls.filter(([url]) => url === '/api/bags').map(([, init]) => JSON.parse(init!.body as string))

async function open() {
  const router = createAppRouter(createMemoryHistory())
  await router.push('/scan')
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  const choosePhoto = async () => {
    const input = page.find('input[type=file]')
    Object.defineProperty(input.element, 'files', { value: [new File(['x'], 'bag.jpg')], configurable: true })
    await input.trigger('change')
    await vi.waitFor(() => expect(page.find('form').exists() || page.find('[role=alert]').exists()).toBe(true))
  }
  return { page, choosePhoto }
}

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
  readPhoto.mockResolvedValue([label])
})
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

test('adds a new part from a photo, with the quantity and location', async () => {
  fetchMock.mockImplementation(async (url) =>
    url === '/api/bags/read'
      ? json(scanned())
      : json({ id: '1', name: 'Capacitor', quantityInStock: 90, location: 'Drawer 3' }),
  )
  const { page, choosePhoto } = await open()
  expect(page.text()).toContain('Take a photo of the label instead')

  await choosePhoto()
  expect(page.text()).toContain('This part is new')
  const [quantity, used, price, , location] = page.findAll('form input')
  expect((price!.element as HTMLInputElement).value).toBe('0.0123')
  expect(page.find('#price-help').text()).toContain("TME's price today for 100 pieces")
  expect((quantity!.element as HTMLInputElement).value).toBe('100')
  await used!.setValue(5)
  expect(page.find('form button').text()).toBe('Add 95 to stock')
  await quantity!.setValue(95)
  await location!.setValue(' Drawer 3 ')
  await page.find('form').trigger('submit')
  await flushPromises()

  expect(sent()).toEqual([
    {
      text: label, partId: null, newPart: scanned().newPart, quantity: 90, location: 'Drawer 3',
      unitPrice: 0.0123, currency: 'EUR', again: false,
    },
  ])
  expect(page.find('form').exists()).toBe(false)
  expect(page.text()).toContain('+90')
})

test('warns about a bag that was added before', async () => {
  const existing = { id: '1', name: 'Capacitor', quantityInStock: 100, location: 'Drawer 3', costCurrency: 'PLN', vendors: [] } as unknown as ScannedBag['existing']
  fetchMock.mockImplementation(async (url) =>
    url === '/api/bags/read'
      ? json(scanned({ existing, newPart: null, receivedBefore: [{ quantity: 100, receivedAt: '2026-01-02T03:04:05Z', fromInvoice: false }] }))
      : json({ ...existing, quantityInStock: 200 }),
  )
  const { page, choosePhoto } = await open()

  await choosePhoto()
  expect(page.text()).toContain('You already added this bag')
  await page.findAll('form button')[1]!.trigger('click')
  expect(sent()).toEqual([])

  await choosePhoto()
  await page.find('form').trigger('submit')
  await flushPromises()
  // The part's cost is in PLN, so TME's price in EUR isn't suggested.
  expect(sent()[0]).toMatchObject({ partId: '1', location: 'Drawer 3', unitPrice: null, currency: null, again: true })
})

test('hides the camera while it looks up a bag, and shows it again if that fails', async () => {
  let answer: (response: Response) => void = () => {}
  fetchMock.mockImplementation((url) =>
    url === '/api/bags/read' ? new Promise((resolve) => (answer = resolve)) : Promise.resolve(json([])),
  )
  const { page, choosePhoto } = await open()
  const button = (name: string) => page.findAll('main button').find((item) => item.text() === name)
  const cameraShown = () => page.find<HTMLElement>('.photo').element.parentElement!.parentElement!.style.display !== 'none'
  const lookUp = async () => {
    void choosePhoto().catch(() => {})
    await vi.waitFor(() => expect(page.text()).toContain('Looking up A1…'))
  }

  await lookUp()
  expect(cameraShown()).toBe(false)
  answer(new Response(null, { status: 502 }))
  await flushPromises()
  expect(cameraShown()).toBe(true)
  expect(page.find('[role=alert]').text()).toContain('Something went wrong on the server')

  await button('Try again')!.trigger('click')
  expect(cameraShown()).toBe(false)
  expect(page.find('[role=alert]').exists()).toBe(false)
  await button('Cancel')!.trigger('click')
  expect(cameraShown()).toBe(true)
  // An answer that comes after all is ignored.
  answer(json(scanned()))
  await flushPromises()
  expect(page.find('form').exists()).toBe(false)

  await lookUp()
  answer(json(scanned()))
  await flushPromises()
  expect(page.find('form').exists()).toBe(true)
  expect(cameraShown()).toBe(false)
})

test('says when a photo has no code or the code is something else', async () => {
  const { page, choosePhoto } = await open()
  readPhoto.mockResolvedValueOnce([])
  await choosePhoto()
  expect(page.find('[role=alert]').text()).toContain('No QR code found')

  fetchMock.mockResolvedValue(json({ errors: { Scan: ["This code isn't from a TME bag."] } }, 400))
  await choosePhoto()
  await flushPromises()
  expect(page.find('[role=alert]').text()).toContain("isn't from a TME bag")
})
