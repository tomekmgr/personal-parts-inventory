import { flushPromises, mount } from '@vue/test-utils'
import LZString from 'lz-string'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { AssemblyRun, AssemblyStep, Cost, Project, ProjectLine } from '../api'
import { boardCostText, costText } from '../cost'
import { createAppRouter } from '../router'
import type { Drawing } from './drawing'
import { NotAnIbom, readIbom } from './ibom'
import { listReferences, planSteps, startPhases, type PlannedPhase } from './steps'

/** A footprint with its pads in a row. */
const footprint = (ref: string, layer: 'F' | 'B', pads: number, { pitch = 2, size = [3, 1.5], type = 'smd' } = {}) => ({
  ref,
  layer,
  bbox: { size, pos: [10, 5], relpos: [-1, -0.5], angle: 90 },
  pads: Array.from({ length: pads }, (_, index) => ({
    pos: [index * pitch, 0],
    size: [1, 0.5],
    angle: 90,
    shape: 'rect',
    type,
    layers: type === 'th' ? ['F', 'B'] : [layer],
    ...(type === 'th' && { drillsize: [0.4, 0.4], drillshape: 'circle' }),
    ...(index === 0 && { pin1: 1 }),
  })),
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
  edges_bbox: { minx: 0, miny: 0, maxx: 40, maxy: 20 },
  edges: [
    { type: 'segment', start: [0, 0], end: [40, 0], width: 0.1 },
    { type: 'arc', start: [40, 10], radius: 10, startangle: -90, endangle: 90, width: 0.1 },
  ],
  drawings: {
    silkscreen: {
      F: [
        { type: 'circle', start: [5, 5], radius: 1, width: 0.2, filled: 1 },
        { svgpath: 'M1 1L2 2', thickness: 0.15, ref: 1 },
        { svgpath: 'M3 3L4 4', thickness: 0.15, val: 1 },
      ],
      B: [],
    },
  },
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
  unitsEach: 1,
  part: part
    ? { id: part, name: part, manufacturerPartNumber: null, manufacturer: null, package: null, quantityInStock: 5, packSize: 1, unit: null, substitutes: [] }
    : null,
})
const project = (...lines: ProjectLine[]): Project => ({
  id: 'p', name: 'Station', notes: null, plannedQuantity: 2, createdAt: '', updatedAt: '', lines,
  fixedCosts: [], phases: [], flow: null, sellPrice: null, sellCurrency: null,
})
const station = project(
  line('J1', 'socket'),
  line('C1,C2,C3', 'capacitor'),
  line('D1', 'led'),
  line('U1', 'chip'),
  line('U2', null),
)
const phases: PlannedPhase[] = [
  { key: 'Top', name: 'Top side', kind: 'Top' },
  { key: 'Test', name: 'Test', kind: 'Test' },
  { key: 'Bottom', name: 'Bottom side', kind: 'Bottom' },
]
const summary = (steps: { phase: number; references: string | null; quantity: number }[], of: { kind: string }[] = phases) =>
  steps.map((step) => `${of[step.phase]!.kind} ${step.quantity} ${step.references}`)

const step = (id: string, phaseId: string, changes: Partial<AssemblyStep> = {}): AssemblyStep => ({
  id, phaseId, name: `Part ${id}`, references: id, value: null, quantity: 1, unitsEach: 1, placedOn: [],
  part: { id: `part ${id}`, manufacturerPartNumber: null, package: '0603', location: 'Drawer 1', quantityInStock: 10, packSize: 1, unit: null, needsCount: false, substitutes: [] },
  ...changes,
})

test('reads the board from an iBOM file, compressed or not', () => {
  const { footprints: board, drawing } = readIbom(ibomFile)

  expect(board.map((item) => item.reference)).toEqual(['J1', 'D1', 'C1', 'C2', 'C3', 'U2', 'U1', 'R9'])
  expect(board[0]).toMatchObject({ side: 'Top', throughHole: true, pads: 6, area: 4.5 })
  expect(board[0]!.pitch).toBeCloseTo(2.54)
  expect(readIbom(page(`var pcbdata = ${JSON.stringify(pcbData)}`))).toEqual({ footprints: board, drawing })
  expect(() => readIbom('<html></html>')).toThrow(NotAnIbom)
  expect(() => readIbom(page('var pcbdata = {"footprints": 1}'))).toThrow(NotAnIbom)
})

test('reads what it takes to draw the board', () => {
  const drawing = readIbom(ibomFile).drawing!

  expect(drawing.box).toEqual({ x: 0, y: 0, width: 40, height: 20 })
  expect(drawing.outline.map((shape) => shape.path)).toEqual(['M0 0L40 0', 'M40 0A10 10 0 0 1 40 20'])
  // The value of a part, such as "10k", is left out. Its reference stays.
  expect(drawing.silkscreen.Top).toEqual([
    { path: 'M4 5a1 1 0 1 0 2 0a1 1 0 1 0 -2 0Z', line: undefined },
    { path: 'M1 1L2 2', line: 0.15 },
  ])
  const part = (reference: string) => drawing.parts.find((item) => item.reference === reference)!
  expect(part('C3').side).toBe('Bottom')
  expect(part('C1').box).toEqual({ transform: 'translate(10 5) rotate(-90) translate(-1 -0.5)', width: 3, height: 1.5 })
  expect(part('J1').pads[1]).toMatchObject({
    shape: { path: 'M-0.5 -0.25h1v0.5h-1v-0.5Z', transform: 'translate(2.54 0) rotate(-90)' },
    sides: ['Top', 'Bottom'],
    hole: { transform: 'translate(2.54 0) rotate(-90)' },
  })
  // Pin 1 matters for a diode, but not for a small capacitor.
  expect(['D1', 'C1', 'U1'].map((reference) => part(reference).pads[0]!.first)).toEqual([true, undefined, true])
})

test('a run works with a file that can not be drawn', () => {
  const { drawings: _, ...rest } = pcbData
  const board = readIbom(page(`var pcbdata = ${JSON.stringify(rest)}`))

  expect(board.drawing).toBeNull()
  expect(board.footprints).toHaveLength(8)
})

test('splits references and ranges', () => {
  expect(listReferences('C1, C3-C5 R1;R2-R3')).toEqual(['C1', 'C3', 'C4', 'C5', 'R1', 'R2', 'R3'])
  expect(listReferences(null)).toEqual([])
})

test('suggests fine-pitch chips first and through-hole parts last', () => {
  const plan = planSteps(station, phases, readIbom(ibomFile).footprints)

  expect(summary(plan.steps)).toEqual([
    'Top 1 U1', 'Top 1 U2', 'Top 2 C1, C2', 'Bottom 1 C3', 'Top 1 D1', 'Bottom 1 J1',
  ])
  expect(plan.notInProject).toEqual(['R9'])
  expect(plan.notOnBoard).toEqual([])
})

test('gives every piece a step, also those that are not on the board', () => {
  const plan = planSteps(project(line('C1,C8', 'capacitor'), line(null, 'cable', 2)), phases, readIbom(ibomFile).footprints)

  expect(summary(plan.steps)).toEqual(['Top 1 C1', 'Bottom 2 null', 'Bottom 1 C8'])
  expect(plan.notOnBoard).toEqual([
    { lineId: 'line C1,C8', name: 'C8 capacitor', quantity: 1, phase: 'Bottom' },
    { lineId: 'line null', name: 'cable', quantity: 2, phase: 'Bottom' },
  ])
})

test('keeps the order of the last run, with or without a new file', () => {
  const previous = [
    step('D1', 'Top'), step('C1, C2', 'Top'), step('U1', 'Top'), step('J1', 'Top'), step('U2', 'Bottom'), step('C3', 'Bottom'),
  ]
  const order = ['Top 1 D1', 'Top 2 C1, C2', 'Top 1 U1', 'Top 1 J1', 'Bottom 1 U2', 'Bottom 1 C3']

  expect(summary(planSteps(station, phases, null, previous).steps)).toEqual(order)
  // R9 is new in the project, so it goes after what is known.
  const changed = project(line('R9', 'resistor'), ...station.lines)
  expect(summary(planSteps(changed, phases, readIbom(ibomFile).footprints, previous).steps)).toEqual([...order, 'Bottom 1 R9'])
})

test('keeps steps of the same part apart if the last run had them apart', () => {
  const resistor = line('R1, R2', 'resistor')
  const part = { ...step('R1', 'Bottom').part!, id: resistor.part!.id }
  const previous = [
    { ...step('R1', 'Bottom'), part },
    step('J1', 'Bottom'),
    { ...step('R2', 'Bottom'), part },
  ]
  const lines = [resistor, line('J1', 'header')]
  expect(summary(planSteps(project(...lines), phases, null, previous).steps)).toEqual(['Bottom 1 R1', 'Bottom 1 J1', 'Bottom 1 R2'])

  // A piece without a place joins the first step of its part.
  const more = { ...resistor, quantity: 3 }
  expect(summary(planSteps(project(more, lines[1]!), phases, null, previous).steps)).toEqual([
    'Bottom 2 R1', 'Bottom 1 J1', 'Bottom 1 R2',
  ])
})

test('puts parts into the phases of the user', () => {
  const own: PlannedPhase[] = [
    { key: 'a', name: 'Bottom', kind: 'Bottom' },
    { key: 'b', name: 'Check', kind: 'Test' },
    { key: 'c', name: 'Top', kind: 'Top' },
    { key: 'd', name: 'Pack', kind: 'Other' },
  ]
  const boxed = project(line('C1,C3', 'capacitor'), line(null, 'box', 1), line(null, 'cable', 1))
  const board = readIbom(ibomFile).footprints
  expect(summary(planSteps(boxed, own, board).steps, own)).toEqual(['Top 1 C1', 'Bottom 1 C3', 'Other 1 null', 'Other 1 null'])

  // The user solders the cable with the top side, and the next run remembers that.
  boxed.lines[2]!.id = 'cable'
  const { steps } = planSteps(boxed, own, board, [], { cable: 'c' })
  expect(steps.filter((item) => own[item.phase]!.kind === 'Top').map((item) => item.partId)).toEqual(['capacitor', 'cable'])
  const last = steps.map((item, index): AssemblyStep => ({
    ...step(`${index}`, own[item.phase]!.key), references: item.references, part: { ...step('', '').part!, id: item.partId! },
  }))
  expect(planSteps(boxed, own, null, last).steps).toEqual(steps)

  // Without a top phase, its parts go to the first one that isn't a test.
  const less = own.filter((phase) => phase.kind !== 'Top')
  expect(summary(planSteps(boxed, less, board, last).steps, less)).toContain('Bottom 1 C1')
  expect(planSteps(boxed, [own[1]!], board).steps).toEqual([])
})

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** Plays the server for one run, and lists what was sent to it. */
function serve(run: AssemblyRun, drawing: Drawing | null = null) {
  const sent: string[] = []
  fetchMock.mockImplementation(async (url, init) => {
    const body = init?.body ? JSON.parse(init.body as string) : null
    if (init?.method) sent.push(`${String(url).split('/').slice(3).join('/')} ${init.body}`)
    const action = String(url).split('/').at(-1)
    if (action === 'drawing') {
      if (!body) return json({ data: drawing && JSON.stringify(drawing) })
      drawing = JSON.parse(body.data)
      return new Response(null, { status: 204 })
    }
    for (const { stepId, board } of body?.placements ?? []) {
      const target = run.steps.find((item) => item.id === stepId)!
      target.placedOn = target.placedOn.filter((number) => number !== board)
      if (action === 'place') target.placedOn.push(board)
      target.part!.quantityInStock += action === 'place' ? -target.quantity : target.quantity
    }
    if (body?.partId) {
      const target = run.steps.find((item) => String(url).includes(`/steps/${item.id}/`))!
      const { substitutes, ...part } = target.part!
      const next = substitutes.find((item) => item.id === body.partId)!
      target.part = { ...part, ...next, substitutes: [{ ...part, name: target.name }] }
    }
    if (body?.change) {
      run.steps.find((item) => String(url).includes(encodeURIComponent(item.part!.id)))!.part!.quantityInStock += body.change
      return new Response(null, { status: 204 })
    }
    if (body?.steps)
      run.steps = body.steps.map((item: { id: string; phaseId: string }) => ({
        ...run.steps.find((other) => other.id === item.id)!,
        phaseId: item.phaseId,
      }))
    if (body && 'passed' in body) {
      const phase = run.phases.find((item) => String(url).includes(`/phases/${item.id}/`))!
      phase.checks = phase.checks.filter((check) => check.board !== Number(action))
      if (body.passed !== null) phase.checks.push({ board: Number(action), passed: body.passed })
      for (const board of run.boards)
        board.isSetAside = run.phases.some((item) => item.checks.some((check) => check.board === board.number && !check.passed))
    }
    return json(run)
  })
  return sent
}

const noCost: Cost = { totals: [], isEstimated: false, withoutPrice: 0 }
const newRun = (): AssemblyRun => ({
  cost: noCost, expectedCost: noCost,
  id: 'r', projectId: 'p', projectName: 'Station', createdAt: '2026-01-02T03:04:05Z',
  boards: [1, 2].map((number) => ({ number, isSetAside: false, isFinished: false, cost: noCost })),
  phases: phases.map(({ key, name, kind }) => ({ id: key, name, kind, checks: [] })),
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
  vi.restoreAllMocks()
  localStorage.clear()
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
  expect(wrapper.text()).toContain('Top side is done on every board.')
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

test('dragging a step saves the new order once, and Escape cancels it', async () => {
  const sent = serve(newRun())
  const { wrapper } = await open('/assembly/r')
  // jsdom has no layout, so every row is 10 px high.
  const rows = () => wrapper.findAll('.steps li')
  vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(function (this: Element) {
    const top = [...(this.parentElement?.children ?? [])].indexOf(this) * 10
    return { top, bottom: top + 10 } as DOMRect
  })
  const names = () => rows().map((row) => row.find('strong').text())
  const before = names()
  const pointer = (type: string, clientY: number) => {
    const event = new MouseEvent(type, { clientY, bubbles: true })
    return Object.assign(event, { pointerId: 1, pointerType: 'touch', isPrimary: true })
  }
  const drag = async (selector: string, end: () => void) => {
    rows()[0]!.find(selector).element.dispatchEvent(pointer('pointerdown', 5))
    window.dispatchEvent(pointer('pointermove', before.length * 10))
    await flushPromises()
    const during = names()
    end()
    await flushPromises()
    return during
  }
  const drop = () => window.dispatchEvent(pointer('pointerup', before.length * 10))
  const moved = [...before.slice(1), before[0]]

  expect(await drag('.handle', () => window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })))).toEqual(moved)
  expect(names()).toEqual(before)
  // A finger scrolls the page anywhere but on the handle.
  expect(await drag('.step', drop)).toEqual(before)
  expect(sent).toEqual([])

  await drag('.handle', drop)
  expect(names()).toEqual(moved)
  expect(sent).toHaveLength(1)
  expect(sent[0]).toMatch(/^r\/order /)
  wrapper.unmount()
})

test('closes a run when everything is saved, and stays if a change fails', async () => {
  const run = newRun()
  serve(run)
  const answer = fetchMock.getMockImplementation()!
  let release = (_: Response) => {}
  fetchMock.mockImplementation((url, init) => {
    if (init?.method) return new Promise((resolve) => (release = resolve))
    if (url === '/api/assembly-runs')
      return Promise.resolve(
        json([{ id: 'r', projectId: 'p', projectName: 'Station', createdAt: '', boards: 2, finished: 0, setAside: 0, cost: noCost, expectedCost: noCost }]),
      )
    return answer(url, init)
  })
  const { wrapper, click } = await open('/assembly/r')
  expect(wrapper.find('.saved').text()).toContain('Every change is saved')

  await pressSpace()
  expect(wrapper.find('.saved').text()).toBe('Saving…')
  await click('Save and close')
  release(json({ title: 'Broken' }, 500))
  await flushPromises()
  expect(wrapper.find('.saved').text()).toBe("The last change wasn't saved.")

  await pressSpace()
  await click('Save and close')
  expect(wrapper.find('.current').exists()).toBe(true)
  release(json(run))
  await flushPromises()
  expect(wrapper.find('.notice').text()).toBe('Station is saved. 0 of 2 finished. Choose Continue to go on where you stopped.')
  await wrapper.findAll('a').find((link) => link.text() === 'Continue')!.trigger('click')
  await flushPromises()
  expect(wrapper.find('.current').exists()).toBe(true)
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
  await wrapper.find('select[aria-label="Move Part U1 to another phase"]').setValue('Bottom')
  await flushPromises()
  expect(run.steps.map((item) => `${item.phaseId} ${item.id}`)).toEqual(['Top C1', 'Bottom J1', 'Bottom U1'])

  for (let i = 0; i < 4; i++) await click('Undo')
  expect(JSON.stringify(run)).toBe(before)
  expect(current()).toBe('Board 1: 1 × Part U1')
  expect(wrapper.findAll('.page-head button')[0]!.attributes('disabled')).toBeDefined()
  wrapper.unmount()
})

test('warns before the phase when parts are short, and skips boards set aside', async () => {
  const run = newRun()
  run.steps[1]!.part!.quantityInStock = 3
  serve(run)
  const { wrapper, click, current } = await open('/assembly/r')
  expect(wrapper.find('.errors').text()).toBe('Not enough Part C1 for this phase: 4 needed, 3 in stock.')

  await click('Test')
  await click('Set aside')
  await click('Bottom side')

  expect(current()).toBe('Board 2: 1 × Part J1')
  await click('Top side')
  expect(wrapper.find('.errors').exists()).toBe(false)
  wrapper.unmount()
})

test('leaves a board that is set aside, also when the next session opens before the answer', async () => {
  serve(newRun())
  const { wrapper, click, current } = await open('/assembly/r')

  await click('Test')
  // Not awaited in between, like fast clicks on a slow network.
  await Promise.all([click('Set aside'), click('Bottom side')])

  expect(current()).toBe('Board 2: 1 × Part J1')
  wrapper.unmount()
})

test('shows the current part on the board, and lets the user click another one', async () => {
  const run = newRun()
  serve(run, readIbom(ibomFile).drawing)
  const { wrapper, click, current } = await open('/assembly/r')
  const parts = (which: string) => wrapper.findAll(`.footprint${which} title`).map((title) => title.text())

  expect(wrapper.find('.board figcaption').text()).toContain('Top side')
  expect(parts('.selected')).toEqual(['U1'])
  await pressSpace()
  expect(parts('.selected')).toEqual(['C1'])
  expect(parts('.placed')).toEqual(['U1'])

  await wrapper.findAll('.footprint').find((part) => part.find('title').text() === 'U1')!.trigger('click')
  expect(current()).toBe('Board 1: 1 × Part U1')
  // It has no step in this run.
  await wrapper.findAll('.footprint').find((part) => part.find('title').text() === 'U2')!.trigger('click')
  expect(current()).toBe('Board 1: 1 × Part U1')

  // J1 is soldered in the bottom session, but goes in from the top.
  await click('Bottom side')
  expect(parts('.selected')).toEqual(['J1'])
  expect(wrapper.find('.board figcaption').text()).toContain('Top side')
  wrapper.unmount()
})

test('asks for the file when a run has no picture', async () => {
  const sent = serve(newRun())
  const { wrapper } = await open('/assembly/r')
  const file = wrapper.find<HTMLInputElement>('#ibom')
  const choose = (content: string) => {
    Object.defineProperty(file.element, 'files', { value: [new File([content], 'ibom.html')], configurable: true })
    return file.trigger('change')
  }

  await choose(page(`var pcbdata = ${JSON.stringify({ ...pcbData, footprints: [footprint('X9', 'F', 2)] })}`))
  await vi.waitFor(() => expect(wrapper.find('[role=alert]').text()).toBe("ibom.html doesn't have a picture of this board."))
  await choose(ibomFile)
  await vi.waitFor(() => expect(wrapper.find('.board').exists()).toBe(true))
  expect(sent[0]).toMatch(/^r\/drawing /)
  wrapper.unmount()
})

test('shows the expected cost of a run before anything is placed', async () => {
  const cost: Cost = { totals: [{ amount: 12, currency: 'EUR' }, { amount: 1.5, currency: 'PLN' }], isEstimated: true, withoutPrice: 1 }
  const run = { ...newRun(), expectedCost: cost }
  serve(run)
  const { wrapper } = await open('/assembly/r')
  const text = () => wrapper.find('.cost').text().replace(/\s+/g, ' ')
  expect(text()).toContain('Expected cost of parts: about 12.00 EUR + 1.50 PLN, about 6.00 EUR + 0.75 PLN per board.')
  expect(text()).toContain('1 step has parts without a price')
  expect(text()).not.toContain('Placed so far')

  // The board that was set aside makes the others more expensive.
  expect(boardCostText({ boards: 3, setAside: 2, expectedCost: { ...cost, isEstimated: false } })).toBe('12.00 EUR + 1.50 PLN')
  expect(boardCostText({ boards: 1, setAside: 1, expectedCost: cost })).toBe('')
  expect(costText({ totals: [{ amount: 0.0123, currency: 'EUR' }], isEstimated: false })).toBe('0.0123 EUR')
})

test('lists the expected cost of a new run', async () => {
  const expectedCost: Cost = { totals: [{ amount: 9, currency: 'PLN' }], isEstimated: false, withoutPrice: 0 }
  fetchMock.mockImplementation(async () =>
    json([{ id: 'r', projectId: 'p', projectName: 'Station', createdAt: '', boards: 3, finished: 0, setAside: 0, cost: noCost, expectedCost }]),
  )
  const { wrapper } = await open('/assembly')
  expect(wrapper.find('[data-label="Cost of parts"]').text().replace(/\s+/g, ' ')).toBe('9.00 PLN expected 3.00 PLN per board')
})

test('builds again with the flow of a chosen run', async () => {
  const flow = (id: string, order: string[], boards: number): AssemblyRun => ({
    ...newRun(), id,
    boards: Array.from({ length: boards }, (_, index) => ({ number: index + 1, isSetAside: false, isFinished: false, cost: noCost })),
    steps: order.map((references) => step(references, references === 'D1' ? 'Bottom' : 'Top')),
  })
  const order = ['J1', 'C1, C2, C3', 'U2', 'D1', 'U1']
  const runs = [flow('new', [...order].reverse(), 9), flow('old', order, 4)]
  const drawing = readIbom(ibomFile).drawing!
  let started: { boards: number; phases: { kind: string }[]; steps: { phase: number; references: string; quantity: number }[] } | undefined
  let saved: unknown
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method === 'PUT') {
      saved = [url, JSON.parse(init.body as string).data]
      return new Response(null, { status: 204 })
    }
    if (init?.method === 'POST') {
      started = JSON.parse(init.body as string)
      return json(newRun(), 201)
    }
    if (String(url).endsWith('/drawing')) return json({ data: String(url).includes('/old/') ? JSON.stringify(drawing) : null })
    if (url === '/api/projects') return json([{ id: 'p', name: 'Station' }])
    if (url === '/api/projects/p') return json({ ...station, plannedQuantity: 0 })
    if (url === '/api/assembly-runs')
      return json(runs.map(({ id, boards }) => ({ id, projectId: 'p', projectName: 'Station', createdAt: '', boards: boards.length, finished: 0, setAside: 0, cost: noCost, expectedCost: noCost })))
    return json(runs.find((run) => String(url).endsWith(`/${run.id}`)) ?? newRun())
  })
  const { wrapper } = await open('/assembly')
  await wrapper.findAll('a.button').filter((link) => link.text() === 'Build again')[1]!.trigger('click')
  await flushPromises()

  expect(wrapper.find<HTMLSelectElement>('select').element.value).toBe('p')
  expect(wrapper.find<HTMLInputElement>('#boards').element.value).toBe('4')
  expect(wrapper.find('.notice').text()).toContain('Uses the phases, mount order and board picture')
  await wrapper.find('#boards').setValue('6')
  await wrapper.find('form').trigger('submit')
  await flushPromises()

  expect(started!.boards).toBe(6)
  expect(summary(started!.steps, started!.phases)).toEqual(['Top 1 J1', 'Top 3 C1, C2, C3', 'Top 1 U2', 'Bottom 1 D1', 'Top 1 U1'])
  expect(saved).toEqual(['/api/assembly-runs/r/drawing', JSON.stringify(drawing)])
  wrapper.unmount()
})

test('starts from the flow of the project, also without any run', async () => {
  const drawing = readIbom(ibomFile).drawing!
  const own: Project = {
    ...station,
    plannedQuantity: 0,
    // The user renamed the top side and added packaging after saving the flow.
    phases: [{ name: 'Pack', kind: 'Other' }, { name: 'Bottom', kind: 'Bottom' }, { name: 'Front', kind: 'Top' }],
    flow: {
      savedAt: '2026-01-02T03:04:05Z',
      phases: [{ name: 'Top side', kind: 'Top' }, { name: 'Bottom', kind: 'Bottom' }],
      steps: [
        { phase: 1, partId: 'socket', references: 'J1', value: null },
        { phase: 0, partId: 'capacitor', references: 'C1, C2, C3', value: null },
        { phase: 0, partId: null, references: 'U2', value: null },
        { phase: 1, partId: 'led', references: 'D1', value: null },
        { phase: 0, partId: 'chip', references: 'U1', value: null },
      ],
    },
  }
  let runs: unknown[] = []
  let started: { phases: { kind: string }[]; steps: { phase: number; references: string; quantity: number }[] } | undefined
  let copied: unknown
  const read: string[] = []
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method === 'PUT') {
      copied = [url, JSON.parse(init.body as string).data]
      return new Response(null, { status: 204 })
    }
    if (init?.method === 'POST') {
      started = JSON.parse(init.body as string)
      return json(newRun(), 201)
    }
    read.push(String(url))
    if (url === '/api/projects/p/drawing') return json({ data: JSON.stringify(drawing) })
    if (url === '/api/projects') return json([{ id: 'p', name: 'Station' }])
    if (url === '/api/projects/p') return json(own)
    if (url === '/api/assembly-runs') return json(runs)
    return json(newRun())
  })
  const first = await open('/assembly/new')
  await first.wrapper.find('select').setValue('p')
  await flushPromises()
  expect(first.wrapper.find('.notice').text()).toContain('that you saved to the project on')
  await first.wrapper.find('form').trigger('submit')
  await flushPromises()

  expect(summary(started!.steps, started!.phases)).toEqual(['Bottom 1 J1', 'Top 3 C1, C2, C3', 'Top 1 U2', 'Bottom 1 D1', 'Top 1 U1'])
  expect(copied).toEqual(['/api/assembly-runs/r/drawing', JSON.stringify(drawing)])
  first.wrapper.unmount()

  // The last run doesn't count, except for the number of boards.
  runs = [{ id: 'last', projectId: 'p', boards: 4 }]
  const second = await open('/assembly/new')
  await second.wrapper.find('select').setValue('p')
  await flushPromises()
  expect(second.wrapper.find<HTMLInputElement>('#boards').element.value).toBe('4')
  expect(second.wrapper.find('.notice').text()).toContain('that you saved to the project on')
  expect(read).not.toContain('/api/assembly-runs/last')
  second.wrapper.unmount()

  // "Build again" repeats the run that the user chose.
  runs = [{ id: 'r', projectId: 'p', boards: 2 }]
  const again = await open('/assembly/new?from=r')
  expect(again.wrapper.findAll<HTMLInputElement>('.phases li input').map((input) => input.element.value)).toEqual(phases.map((phase) => phase.name))
  expect(again.wrapper.find('.notice').text()).toContain('of your run from')
  again.wrapper.unmount()
})

test('edits the phases of a run', async () => {
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) { this.open = true }
  HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) { this.open = false }
  const run = newRun()
  run.phases[1]!.checks = [{ board: 1, passed: true }]
  const sent: { id: string | null; name: string; kind: string; takesStepsOf: string[] }[][] = []
  let refuse = false
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method !== 'PUT') return json(String(url).endsWith('/drawing') ? { data: null } : run)
    if (refuse) return json({ title: 'No' }, 500)
    const { phases: list } = JSON.parse(init.body as string) as { phases: (typeof sent)[number] }
    sent.push(list)
    const added = (index: number) => `added ${index}`
    list.forEach((item, index) => {
      for (const step of run.steps) if (item.takesStepsOf.includes(step.phaseId)) step.phaseId = item.id ?? added(index)
    })
    run.phases = list.map(({ id, name, kind }, index) => ({
      id: id ?? added(index), name, kind: kind as 'Top', checks: run.phases.find((phase) => phase.id === id)?.checks ?? [],
    }))
    return json(run)
  })
  const { wrapper, click } = await open('/assembly/r')
  const names = () => wrapper.findAll('.stages [aria-pressed]').map((button) => button.text().replace(/ \d.*/, ''))
  const dialog = () => wrapper.find<HTMLDialogElement>('.phases-dialog')
  const save = async () => {
    await dialog().find('form').trigger('submit')
    await flushPromises()
  }

  await click('Edit phases')
  await dialog().find('li input').setValue('Front')
  await click('Move Test up')
  await click('Packaging')
  // Space types into the editor, and places nothing.
  await pressSpace()
  await save()
  expect(dialog().element.open).toBe(false)
  expect(names()).toEqual(['Test', 'Front', 'Bottom side', 'Packaging'])
  expect(sent[0]!.map((phase) => phase.id)).toEqual(['Test', 'Top', 'Bottom', null])
  expect(sent[0]!.flatMap((phase) => phase.takesStepsOf)).toEqual([])
  expect(wrapper.find('.stages [aria-pressed=true]').text()).toContain('Front')

  await click('Undo')
  expect(names()).toEqual(['Top side', 'Test', 'Bottom side'])

  // The steps of a phase that goes away need another one.
  await click('Edit phases')
  await click('Remove Top side')
  await click('Remove Test')
  expect(dialog().text()).toContain('2 steps of Top side go to')
  expect(dialog().text()).toContain('what you marked on the boards in Test')
  await click('Other work')
  await dialog().find('.move select').setValue('new 2')
  refuse = true
  await save()
  expect(dialog().element.open).toBe(true)
  expect(dialog().find('.errors').exists()).toBe(true)
  refuse = false
  await save()
  expect(sent.at(-1)!.map(({ id, takesStepsOf }) => [id, takesStepsOf])).toEqual([['Bottom', []], [null, ['Top']]])
  expect(names()).toEqual(['Bottom side', 'Other work'])
  expect(wrapper.findAll('button').find((button) => button.text() === 'Undo')!.attributes('disabled')).toBeDefined()
  wrapper.unmount()
})

test('saves the flow of a run to its project only when asked', async () => {
  const sent: string[] = []
  const run = newRun()
  let refuse = false
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method) sent.push(String(url).split('/').at(-1)!)
    if (String(url).endsWith('/save-to-project'))
      return refuse ? json({ title: 'No' }, 500) : new Response(null, { status: 204 })
    return json(String(url).endsWith('/drawing') ? { data: null } : run)
  })
  const { wrapper, click } = await open('/assembly/r')
  const saved = () => wrapper.findAll('button').some((button) => button.text() === 'Saved to project')
  await click('Move Part C1 up')
  expect(sent).toEqual(['order'])
  await click('Save to project')
  expect(sent).toEqual(['order', 'save-to-project'])
  expect(saved()).toBe(true)
  expect(wrapper.find('.saved').text()).toContain('New runs now start like this one.')

  // Placing parts doesn't change the flow, but a new order does. The user decides whether to save that too.
  await pressSpace()
  expect(saved()).toBe(true)
  await click('Move Part C1 up')
  expect(saved()).toBe(false)

  refuse = true
  await click('Save to project')
  expect(saved()).toBe(false)
  expect(wrapper.find('.errors').exists()).toBe(true)
  wrapper.unmount()
})

test('remembers whether to work board by board', async () => {
  serve(newRun())
  const first = await open('/assembly/r')
  await first.click('Same part')
  first.wrapper.unmount()

  const second = await open('/assembly/r')
  await pressSpace()
  expect(second.current()).toBe('Board 2: 1 × Part U1')
  second.wrapper.unmount()
})

test('gives default phases the steps of the last run', () => {
  const last: AssemblyRun = {
    ...newRun(),
    phases: ['First top', 'Second top', 'Bottom side'].map((name, index) => ({
      id: `${index}`, name, kind: index < 2 ? 'Top' : 'Bottom', checks: [],
    })),
  }
  const keys = startPhases(
    [
      { name: 'Back', kind: 'Bottom' },
      { name: 'Front', kind: 'Top' },
      { name: 'first top', kind: 'Top' },
      { name: 'Pack', kind: 'Other' },
    ],
    last,
  ).map((phase) => phase.key)

  // "first top" has the same name, so "Front" gets the other one.
  expect(keys).toEqual(['2', '1', '0', 'default 3'])
})

test.each([
  ['/assembly/new', ['Front', 'Pack'], 'Uses the phases of the project, and the mount order'],
  ['/assembly/new?from=r', ['Top side', 'Test', 'Bottom side'], 'Uses the phases, mount order'],
])('%s starts with the right phases', async (path, names, notice) => {
  const own = { ...station, phases: [{ name: 'Front', kind: 'Top' }, { name: 'Pack', kind: 'Other' }] }
  fetchMock.mockImplementation(async (url) => {
    if (url === '/api/projects') return json([{ id: 'p', name: 'Station' }])
    if (url === '/api/projects/p') return json(own)
    if (url === '/api/assembly-runs') return json([{ id: 'r', projectId: 'p' }])
    return json(newRun())
  })
  const { wrapper } = await open(path)
  await wrapper.find('select').setValue('p')
  await flushPromises()

  expect(wrapper.findAll<HTMLInputElement>('.phases li input').map((input) => input.element.value)).toEqual(names)
  expect(wrapper.find('.notice').text().replace(/\s+/g, ' ')).toContain(notice)
  wrapper.unmount()
})

test('keeps the number of boards that was typed while the project loads', async () => {
  let answer!: (response: Response) => void
  fetchMock.mockImplementation((url) => {
    if (url === '/api/projects/p') return new Promise((resolve) => (answer = resolve))
    if (url === '/api/settings/phases') return Promise.resolve(json({ phases }))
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
  let drawing: unknown
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method === 'PUT') {
      drawing = [url, JSON.parse(JSON.parse(init.body as string).data)]
      return new Response(null, { status: 204 })
    }
    if (url === '/api/assembly-runs/r/drawing') return json({ data: null })
    if (init?.method === 'POST') {
      started = JSON.parse(init.body as string)
      return json(newRun(), 201)
    }
    if (url === '/api/projects') return json([{ id: 'p', name: 'Station' }])
    if (url === '/api/assembly-runs') return json([])
    if (url === '/api/settings/phases') return json({ phases })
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
  expect(wrapper.find('.notice').text()).toContain('6 steps on each board.')
  expect(wrapper.find('.notice').text()).toContain('left out: R9.')
  expect(wrapper.find('.notice').text()).toContain('1 part not chosen')

  await wrapper.find('form').trigger('submit')
  await flushPromises()
  expect(started).toMatchObject({ projectId: 'p', boards: 3, phases: phases.map(({ name, kind }) => ({ name, kind })), steps: { length: 6 } })
  expect(drawing).toEqual(['/api/assembly-runs/r/drawing', JSON.parse(JSON.stringify(readIbom(ibomFile).drawing))])
  expect(router.currentRoute.value.path).toBe('/assembly/r')
  wrapper.unmount()
})

test('takes a substitute for a step, and undoes that', async () => {
  const run = newRun()
  Object.assign(run.steps[0]!.part!, {
    manufacturerPartNumber: 'CL10A',
    quantityInStock: 0,
    substitutes: [
      { id: 'other', name: 'Part U1', manufacturerPartNumber: '0603X', location: 'Drawer 7', quantityInStock: 41 },
      { id: 'empty', name: 'Part U1', manufacturerPartNumber: 'GRM', location: null, quantityInStock: 0 },
    ],
  })
  const sent = serve(run)
  const { wrapper, click } = await open('/assembly/r')
  expect(wrapper.find('.errors').text()).toContain('You can choose a substitute in its step: 0603X, 41 in stock.')
  expect(wrapper.findAll('.current li')).toHaveLength(1)

  await click('Use 0603X instead')
  expect(sent).toEqual(['r/steps/U1/part {"partId":"other"}'])
  expect(wrapper.find('.current').text()).toContain('0603X, 0603, Drawer 7')
  expect(wrapper.find('.current').text()).toContain('41 in stock')
  expect(wrapper.find('.errors').exists()).toBe(false)

  await click('Undo')
  expect(sent[1]).toBe('r/steps/U1/part {"partId":"part U1"}')
  wrapper.unmount()
})

test('works through phases of the user, with two tests and packaging', async () => {
  const run = newRun()
  run.phases = [
    { id: 'Top', name: 'Top side', kind: 'Top', checks: [] },
    { id: 'T1', name: 'Test 1', kind: 'Test', checks: [] },
    { id: 'Bottom', name: 'Bottom side', kind: 'Bottom', checks: [] },
    { id: 'T2', name: 'Test 2', kind: 'Test', checks: [] },
    { id: 'Pack', name: 'Packaging', kind: 'Other', checks: [] },
  ]
  for (const item of run.steps) if (item.phaseId === 'Top') item.placedOn = [1, 2]
  const sent = serve(run)
  const { wrapper, click } = await open('/assembly/r')

  // Opens where the work stopped, which is the first test.
  const open1 = () => wrapper.find('.stages [aria-pressed=true]').text()
  expect(open1()).toBe('Test 1 0 of 2 checked')
  await click('Works')
  expect(sent).toEqual(['r/phases/T1/boards/1 {"passed":true}'])
  await click('Test 2')
  expect(wrapper.find('.tests').text()).toContain('Not done yet: Bottom side')
  await click('Set aside')
  await click('Test 1')
  // A failed second test can't be undone in the first one.
  expect(wrapper.findAll('.tests li')[0]!.findAll('button').every((button) => button.attributes('disabled') !== undefined)).toBe(true)

  // Without parts, the work is marked as done, and a second click takes that back.
  await click('Packaging')
  const done = wrapper.findAll('.tests li')[1]!.find('button')
  expect(done.text()).toBe('Done')
  await done.trigger('click')
  await flushPromises()
  expect(open1()).toBe('Packaging 1 of 1 done')
  await done.trigger('click')
  await flushPromises()
  expect(sent.at(-1)).toBe('r/phases/Pack/boards/2 {"passed":null}')

  // With parts, it places them like any other phase, without the picture of the board.
  await click('Bottom side')
  await wrapper.find('select[aria-label="Move Part J1 to another phase"]').setValue('Pack')
  await flushPromises()
  await click('Packaging')
  expect(wrapper.find('.current h2').text()).toBe('1 × Part J1')
  expect(wrapper.find('.bench #ibom').exists()).toBe(false)
  wrapper.unmount()
})

test('lets the user set the phases of a new run', async () => {
  let started: { phases: { name: string; kind: string }[]; steps: { phase: number; partId: string }[] } | undefined
  const boxed = project(line('C1,C2', 'capacitor'), line(null, 'box', 1))
  fetchMock.mockImplementation(async (url, init) => {
    if (init?.method === 'PUT') return new Response(null, { status: 204 })
    if (init?.method === 'POST') {
      started = JSON.parse(init.body as string)
      return json(newRun(), 201)
    }
    if (String(url).endsWith('/drawing')) return json({ data: null })
    if (url === '/api/projects') return json([{ id: 'p', name: 'Station' }])
    if (url === '/api/assembly-runs') return json([])
    if (url === '/api/settings/phases') return json({ phases })
    return json(url === '/api/projects/p' ? boxed : newRun())
  })
  const { wrapper, click } = await open('/assembly/new')
  await wrapper.find('select').setValue('p')
  await flushPromises()
  const file = wrapper.find<HTMLInputElement>('#ibom')
  Object.defineProperty(file.element, 'files', { value: [new File([ibomFile], 'ibom.html')] })
  await file.trigger('change')
  await vi.waitFor(() => expect(wrapper.find('.phases').exists()).toBe(true))
  const start = () => wrapper.findAll('button').find((button) => button.text() === 'Start run')!

  await click('Test')
  await click('Packaging')
  await click('Remove Bottom side')
  const names = () => wrapper.findAll<HTMLInputElement>('.phases input').map((input) => input.element.value)
  expect(names()).toEqual(['Top side', 'Test', 'Test 2', 'Packaging'])
  await click('Move Packaging up')
  await wrapper.findAll('.phases input')[3]!.setValue('test')
  expect(wrapper.text()).toContain('Two phases have the same name.')
  expect(start().attributes('disabled')).toBeDefined()
  await wrapper.findAll('.phases input')[3]!.setValue('Final test')

  // The box starts in the last phase that isn't a test.
  const place = wrapper.find<HTMLSelectElement>('.off-board select')
  expect(place.findAll('option').map((option) => option.text())).toEqual(['Top side', 'Packaging'])
  expect(place.element.selectedOptions[0]!.text).toBe('Packaging')
  await wrapper.find('form').trigger('submit')
  await flushPromises()
  expect(started!.phases).toEqual([
    { name: 'Top side', kind: 'Top' }, { name: 'Test', kind: 'Test' },
    { name: 'Packaging', kind: 'Other' }, { name: 'Final test', kind: 'Test' },
  ])
  expect(started!.steps.map(({ phase, partId }) => [phase, partId])).toEqual([[0, 'capacitor'], [2, 'box']])
  wrapper.unmount()
})

test('says how much to cut for each piece of an itemized part', async () => {
  const run = newRun()
  const strip = { ...step('J1', 'Top').part!, quantityInStock: 44, packSize: 40, unit: 'pins' }
  run.steps = [step('J1', 'Top', { quantity: 2, unitsEach: 6, part: strip })]
  serve(run)
  const { wrapper, click, current } = await open('/assembly/r')

  expect(current()).toBe('Board 1: 2 × 6 pins of Part J1')
  expect(wrapper.find('.current').text()).toContain('44 pins in stock')
  expect(wrapper.find('.errors').exists()).toBe(false)
  await click('Lost one')
  expect(run.steps[0]!.part!.quantityInStock).toBe(38)
  wrapper.unmount()
})
