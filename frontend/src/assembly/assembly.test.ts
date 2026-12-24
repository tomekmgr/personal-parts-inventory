import { flushPromises, mount } from '@vue/test-utils'
import LZString from 'lz-string'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { AssemblyRun, AssemblyStep, Project, ProjectLine } from '../api'
import { createAppRouter } from '../router'
import { NotAnIbom, readIbom } from './ibom'
import { listReferences, planSteps } from './steps'

/** A footprint with its pads in a row. */
const footprint = (ref: string, layer: 'F' | 'B', pads: number, { pitch = 2, size = [3, 1.5], type = 'smd' } = {}) => ({
  ref,
  layer,
  bbox: { size },
  pads: Array.from({ length: pads }, (_, index) => ({ pos: [index * pitch, 0], type })),
})
const pcbData = {
  footprints: [
    footprint('J1', 'F', 6, { pitch: 2.54, type: 'th' }),
    footprint('D1', 'F', 2),
    footprint('C1', 'F', 2),
    footprint('C2', 'F', 2),
    footprint('C3', 'B', 2),
    footprint('U2', 'F', 5, { pitch: 0.95 }),
    footprint('U1', 'F', 32, { pitch: 0.5 }),
    footprint('R9', 'B', 2),
    footprint('LOGO', 'B', 1),
  ],
  bom: { skipped: [8] },
}
const page = (data: string) => `<html>\n<script>\nvar config = {}\n${data}\n</script></html>`
const ibomFile = page(
  `var pcbdata = JSON.parse(LZString.decompressFromBase64("${LZString.compressToBase64(JSON.stringify(pcbData))}"))`,
)

const line = (references: string | null, part: string | null, quantity = listReferences(references).length): ProjectLine => ({
  id: `line ${references}`,
  references,
  value: null,
  footprint: null,
  partNumber: null,
  quantity,
  part: part
    ? { id: part, name: part, manufacturerPartNumber: null, manufacturer: null, package: null, quantityInStock: 5 }
    : null,
})
const project = (...lines: ProjectLine[]): Project => ({
  id: 'p', name: 'Station', notes: null, plannedQuantity: 2, createdAt: '', updatedAt: '', lines,
})
const station = project(
  line('J1', 'socket'),
  line('C1,C2,C3', 'capacitor'),
  line('D1', 'led'),
  line('U1', 'chip'),
  line('U2', null),
)
const summary = (steps: { session: string; references: string | null; quantity: number }[]) =>
  steps.map((step) => `${step.session} ${step.quantity} ${step.references}`)

const step = (id: string, session: 'Top' | 'Bottom', changes: Partial<AssemblyStep> = {}): AssemblyStep => ({
  id, session, name: `Part ${id}`, references: id, value: null, quantity: 1, placedOn: [],
  part: { id: `part ${id}`, manufacturerPartNumber: null, package: '0603', location: 'Drawer 1', quantityInStock: 10, needsCount: false },
  ...changes,
})

test('reads the board from an iBOM file, compressed or not', () => {
  const board = readIbom(ibomFile)

  expect(board.map((item) => item.reference)).toEqual(['J1', 'D1', 'C1', 'C2', 'C3', 'U2', 'U1', 'R9'])
  expect(board[0]).toMatchObject({ side: 'Top', throughHole: true, pads: 6, area: 4.5 })
  expect(board[0]!.pitch).toBeCloseTo(2.54)
  expect(readIbom(page(`var pcbdata = ${JSON.stringify(pcbData)}`))).toEqual(board)
  expect(() => readIbom('<html></html>')).toThrow(NotAnIbom)
  expect(() => readIbom(page('var pcbdata = {"footprints": 1}'))).toThrow(NotAnIbom)
})

test('splits references and ranges', () => {
  expect(listReferences('C1, C3-C5 R1;R2-R3')).toEqual(['C1', 'C3', 'C4', 'C5', 'R1', 'R2', 'R3'])
  expect(listReferences(null)).toEqual([])
})

test('suggests fine-pitch chips first and through-hole parts last', () => {
  const plan = planSteps(station, readIbom(ibomFile))

  expect(summary(plan.steps)).toEqual([
    'Top 1 U1', 'Top 1 U2', 'Top 2 C1, C2', 'Bottom 1 C3', 'Top 1 D1', 'Bottom 1 J1',
  ])
  expect(plan.notInProject).toEqual(['R9'])
  expect(plan.notOnBoard).toEqual([])
})

test('gives every piece a step, also those that are not on the board', () => {
  const plan = planSteps(project(line('C1,C8', 'capacitor'), line(null, 'cable', 2)), readIbom(ibomFile))

  expect(summary(plan.steps)).toEqual(['Top 1 C1', 'Bottom 2 null', 'Bottom 1 C8'])
  expect(plan.notOnBoard).toEqual(['C8'])
})

test('keeps the order of the last run, with or without a new file', () => {
  const previous = [
    step('D1', 'Top'), step('C1, C2', 'Top'), step('U1', 'Top'), step('J1', 'Top'), step('U2', 'Bottom'), step('C3', 'Bottom'),
  ]
  const order = ['Top 1 D1', 'Top 2 C1, C2', 'Top 1 U1', 'Top 1 J1', 'Bottom 1 U2', 'Bottom 1 C3']

  expect(summary(planSteps(station, null, previous).steps)).toEqual(order)
  // R9 is new in the project, so it goes after what is known.
  const changed = project(line('R9', 'resistor'), ...station.lines)
  expect(summary(planSteps(changed, readIbom(ibomFile), previous).steps)).toEqual([...order, 'Bottom 1 R9'])
})

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** Plays the server for one run, and lists what was sent to it. */
function serve(run: AssemblyRun) {
  const sent: string[] = []
  fetchMock.mockImplementation(async (url, init) => {
    const body = init?.body ? JSON.parse(init.body as string) : null
    if (init?.method) sent.push(`${String(url).split('/').slice(3).join('/')} ${init.body}`)
    const action = String(url).split('/').at(-1)
    for (const { stepId, board } of body?.placements ?? []) {
      const target = run.steps.find((item) => item.id === stepId)!
      target.placedOn = target.placedOn.filter((number) => number !== board)
      if (action === 'place') target.placedOn.push(board)
      target.part!.quantityInStock += action === 'place' ? -target.quantity : target.quantity
    }
    if (body?.change) {
      run.steps.find((item) => String(url).includes(encodeURIComponent(item.part!.id)))!.part!.quantityInStock += body.change
      return new Response(null, { status: 204 })
    }
    if (body?.steps)
      run.steps = body.steps.map((item: { id: string; session: 'Top' }) => ({
        ...run.steps.find((other) => other.id === item.id)!,
        session: item.session,
      }))
    if (body?.status) run.boards.find((item) => String(item.number) === action)!.status = body.status
    return json(run)
  })
  return sent
}

const newRun = (): AssemblyRun => ({
  id: 'r', projectId: 'p', projectName: 'Station', createdAt: '2026-01-02T03:04:05Z',
  boards: [1, 2].map((number) => ({ number, status: 'Untested' })),
  steps: [step('U1', 'Top'), step('C1', 'Top', { quantity: 2 }), step('J1', 'Bottom')],
})

async function open(path: string) {
  const router = createAppRouter(createMemoryHistory())
  await router.push(path)
  const wrapper = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  const click = async (name: string) => {
    await wrapper.findAll('main button').find((item) => (item.attributes('aria-label') ?? item.text()).startsWith(name))!.trigger('click')
    await flushPromises()
  }
  const current = () => `${wrapper.find('.current p').text()}: ${wrapper.find('.current h2').text()}`
  return { wrapper, router, click, current }
}

async function pressSpace() {
  document.body.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true }))
  await flushPromises()
}

beforeEach(() => vi.stubGlobal('fetch', fetchMock))
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

test('Space places the part and goes on, board by board', async () => {
  serve(newRun())
  const { wrapper, current } = await open('/assembly/r')

  const seen = [current()]
  for (let i = 0; i < 3; i++) {
    await pressSpace()
    seen.push(current())
  }
  expect(seen).toEqual(['Board 1: 1 × Part U1', 'Board 1: 2 × Part C1', 'Board 2: 1 × Part U1', 'Board 2: 2 × Part C1'])
  await pressSpace()
  expect(wrapper.text()).toContain('The top side is done on every board.')
  wrapper.unmount()
})

test('can place the same part on every board first', async () => {
  const sent = serve(newRun())
  const { wrapper, click, current } = await open('/assembly/r')

  await click('Same part')
  await pressSpace()
  expect(current()).toBe('Board 2: 1 × Part U1')
  await pressSpace()
  expect(current()).toBe('Board 1: 2 × Part C1')
  expect(sent).toEqual([
    'r/place {"placements":[{"stepId":"U1","board":1}]}',
    'r/place {"placements":[{"stepId":"U1","board":2}]}',
  ])
  wrapper.unmount()
})

test('counts every key press, also when they come faster than the answers', async () => {
  const run = newRun()
  serve(run)
  const { wrapper } = await open('/assembly/r')

  for (let i = 0; i < 4; i++)
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true }))
  await flushPromises()

  expect(run.steps.map((item) => item.placedOn)).toEqual([[1, 2], [1, 2], []])
  wrapper.unmount()
})

test('undo takes back a lost part, a whole board and a new order', async () => {
  const run = newRun()
  serve(run)
  const { wrapper, click, current } = await open('/assembly/r')
  const before = JSON.stringify(run)

  await click('Lost one')
  expect(run.steps[0]!.part!.quantityInStock).toBe(9)
  await click('The rest of board 1')
  expect(run.steps.map((item) => item.placedOn)).toEqual([[1], [1], []])
  await click('Move Part C1 up')
  await click('Move Part U1 to the bottom side')
  expect(run.steps.map((item) => `${item.session} ${item.id}`)).toEqual(['Top C1', 'Bottom J1', 'Bottom U1'])

  for (let i = 0; i < 4; i++) await click('Undo')
  expect(JSON.stringify(run)).toBe(before)
  expect(current()).toBe('Board 1: 1 × Part U1')
  expect(wrapper.find('.page-head button').attributes('disabled')).toBeDefined()
  wrapper.unmount()
})

test('warns before the session when parts are short, and skips boards set aside', async () => {
  const run = newRun()
  run.steps[1]!.part!.quantityInStock = 3
  serve(run)
  const { wrapper, click, current } = await open('/assembly/r')
  expect(wrapper.find('.errors').text()).toBe('Not enough Part C1 for this session: 4 needed, 3 in stock.')

  await click('Test')
  await click('Set aside')
  await click('Bottom side')

  expect(current()).toBe('Board 2: 1 × Part J1')
  await click('Top side')
  expect(wrapper.find('.errors').exists()).toBe(false)
  wrapper.unmount()
})

test('keeps the number of boards that was typed while the project loads', async () => {
  let answer!: (response: Response) => void
  fetchMock.mockImplementation((url) => {
    if (url === '/api/projects/p') return new Promise((resolve) => (answer = resolve))
    return Promise.resolve(json(url === '/api/projects' ? [{ id: 'p', name: 'Station' }] : []))
  })
  const { wrapper } = await open('/assembly/new')
  await wrapper.find('select').setValue('p')
  await wrapper.find('#boards').setValue('7')
  answer(json(station))
  await flushPromises()

  expect(wrapper.find<HTMLInputElement>('#boards').element.value).toBe('7')
  wrapper.unmount()
})

test('starts a run from an iBOM file', async () => {
  let started: unknown
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method === 'POST') {
      started = JSON.parse(init.body as string)
      return json(newRun(), 201)
    }
    if (url === '/api/projects') return json([{ id: 'p', name: 'Station' }])
    if (url === '/api/assembly-runs') return json([])
    return json(url === '/api/projects/p' ? station : newRun())
  })
  const { wrapper, router } = await open('/assembly/new')
  const boards = wrapper.find<HTMLInputElement>('#boards')
  await wrapper.find('select').setValue('p')
  await flushPromises()
  expect(boards.element.value).toBe('2')

  const file = wrapper.find<HTMLInputElement>('#ibom')
  const choose = async (content: string) => {
    Object.defineProperty(file.element, 'files', { value: [new File([content], 'ibom.html')], configurable: true })
    await file.trigger('change')
    await vi.waitFor(() => expect(wrapper.find('.notice, .errors').exists()).toBe(true))
  }
  await boards.setValue('3')
  await choose('<html></html>')
  expect(wrapper.find('.errors').text()).toContain("ibom.html isn't an iBOM file")
  await choose(ibomFile)
  await vi.waitFor(() => expect(wrapper.find('.notice').exists()).toBe(true))
  expect(wrapper.find('.notice').text()).toContain('4 steps for the top side, 2 for the bottom.')
  expect(wrapper.find('.notice').text()).toContain('left out: R9.')
  expect(wrapper.find('.notice').text()).toContain('1 line has no part')

  await wrapper.find('form').trigger('submit')
  await flushPromises()
  expect(started).toMatchObject({ projectId: 'p', boards: 3, steps: { length: 6 } })
  expect(router.currentRoute.value.path).toBe('/assembly/r')
  wrapper.unmount()
})
