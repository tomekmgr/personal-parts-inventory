import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from '../App.vue'
import type { BomMatches, NewPart, Project, ProjectPart } from '../api'
import { createAppRouter } from '../router'
import { guessColumns, readBom, readLines } from './bom'

const linkTo = (symbol: string) => `https://www.tme.eu/pl/details/${symbol}/x/y/`
const kicadFile = `"Reference","Value","Datasheet","Footprint","Qty","DNP","Item","Suplier"
"C1,C2","10uF","${linkTo('t491')}","C_0603","2","","",""
"C5","2,2uF","~","C_0603","1","","CL10A105","${linkTo('cl10a105')}"
"U1","STM32C071","","QFN","1","","STM32C071K6U6","${linkTo('stm32c031c6u6')}"
"J1","Conn ""x6""","~","Socket","1","","",""
"R9","390k","~","R_0603","1","DNP","WF06P",""
`

const stocked: ProjectPart = {
  id: 'cap', name: 'Capacitor', manufacturerPartNumber: 'T491', manufacturer: 'KEMET', package: null, quantityInStock: 40, packSize: 1, unit: null, substitutes: [],
}
const fromTme = (number: string): NewPart => ({
  name: `Part ${number}`,
  manufacturerPartNumber: number,
  manufacturer: null,
  category: null,
  package: null,
  location: null,
  notes: null,
  quantityInStock: null,
  averageCost: null,
  costCurrency: null,
  vendors: [{ vendorName: 'TME', sku: number, url: null, unitPrice: null, currency: null }],
})
const matches: BomMatches = {
  problems: [],
  lines: [
    { partNumber: 'T491', linkNumber: 'T491', conflict: false, candidates: [{ existing: stocked, newPart: null }] },
    { partNumber: 'CL10A105', linkNumber: 'CL10A105', conflict: false, candidates: [{ existing: null, newPart: fromTme('CL10A105') }] },
    { partNumber: 'STM32C071K6U6', linkNumber: 'STM32C031C6U6', conflict: true, candidates: [{ existing: null, newPart: fromTme('STM32C031C6U6') }] },
    { partNumber: null, linkNumber: null, conflict: false, candidates: [] },
  ],
}

const fetchMock = vi.fn<typeof fetch>()
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** Answers requests by "METHOD /path", ignoring the query. */
function serve(answers: Record<string, () => Response>) {
  fetchMock.mockImplementation(async (url, init) => {
    const key = `${init?.method ?? 'GET'} ${String(url).split('?')[0]}`
    const answer = answers[key] ?? { 'GET /api/projects': () => json([]) }[key]
    if (!answer) throw new Error(`Unexpected request: ${key}`)
    return answer()
  })
}

const sent = (method: string, path: string) =>
  JSON.parse(
    fetchMock.mock.calls.find(([url, init]) => url === path && init?.method === method)![1]!.body as string,
  )

async function open(path: string) {
  const router = createAppRouter(createMemoryHistory())
  await router.push(path)
  const page = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  const button = (name: string) => page.findAll('button').find((b) => b.text() === name)!
  const labelled = (label: string) => page.find(`[aria-label="${label}"]`)
  const save = async () => {
    await page.find('form').trigger('submit')
    await flushPromises()
  }
  return { page, router, button, labelled, save }
}

async function openWithFile() {
  const opened = await open('/projects/new')
  const input = opened.page.find('input[type=file]')
  Object.defineProperty(input.element, 'files', { value: [new File([kicadFile], 'Station v5.csv')] })
  await input.trigger('change')
  await vi.waitFor(() => expect(opened.page.text()).toContain('Which column holds what?'))
  return opened
}

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
  // jsdom has no modal dialogs.
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) { this.open = true }
  HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) { this.open = false }
})
afterEach(() => {
  fetchMock.mockReset()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

test('reads a KiCad file, its links, and the lines to leave out', () => {
  const bom = readBom(kicadFile)
  const columns = guessColumns(bom.header)
  const { lines, leftOut } = readLines(bom, columns)

  expect(columns).toEqual({ references: 0, quantity: 4, value: 1, footprint: 3, partNumber: 6, dnp: 5 })
  expect(lines.map((l) => [l.references, l.value, l.partNumber, l.quantity, l.links])).toEqual([
    ['C1,C2', '10uF', '', 2, [linkTo('t491')]],
    ['C5', '2,2uF', 'CL10A105', 1, [linkTo('cl10a105')]],
    ['U1', 'STM32C071', 'STM32C071K6U6', 1, [linkTo('stm32c031c6u6')]],
    ['J1', 'Conn "x6"', '', 1, []],
  ])
  expect(leftOut).toEqual(['R9'])
})

test('reads other separators, a title above the header, and one row per component', () => {
  const bom = readBom('\uFEFFSource: board.kicad_sch\r\n\r\nRef;Value;MPN\r\nR1;2,2k;A\r\nR2;2,2k;A\r\nC1 C2 C3;1u;B\r\n')
  const { lines } = readLines(bom, guessColumns(bom.header))

  expect(bom.header).toEqual(['Ref', 'Value', 'MPN'])
  expect(lines.map((l) => [l.references, l.value, l.quantity])).toEqual([
    ['R1,R2', '2,2k', 2],
    ['C1 C2 C3', '1u', 3],
  ])
})

test('reads links from the column where a part number is expected', () => {
  const [blue, red] = [linkTo('blue-5%25'), linkTo('red')]
  const bom = readBom(
    `"Reference","Value","Qty","TME"\n"D1,D2","LED","2","${blue},${red}"\n"D3,D4,D5","LED","3","${blue}, ${red}"\n"J3","SWD","1",""\n`,
  )
  const columns = guessColumns(bom.header, bom.rows)
  expect(columns.partNumber).toBeNull()

  // The same lines, even if the user says that the column holds part numbers.
  for (const partNumber of [null, 3]) {
    const { lines, split } = readLines(bom, { ...columns, partNumber })
    expect(lines.map((l) => [l.references, l.quantity, l.partNumber, l.links])).toEqual([
      ['D1', 1, '', [blue]],
      ['D2', 1, '', [red]],
      ['D3,D4,D5', 3, '', [blue, red]],
      ['J3', 1, '', []],
    ])
    expect(split).toEqual(['D1,D2'])
  }
})

test('warns when lines with different values share a part', async () => {
  const same = matches.lines[0]!
  serve({
    'POST /api/projects/match': () => json({ problems: [], lines: [same, same, matches.lines[3], matches.lines[3]] }),
  })
  const { page, button, labelled } = await openWithFile()
  await button('Find parts').trigger('click')
  await flushPromises()

  expect(page.text()).toContain('Same part as C5 (2,2uF), but this one is 10uF.')
  expect(page.text()).toContain('Same part as C1,C2 (10uF), but this one is 2,2uF.')

  await labelled('Part for C5').setValue(-1)
  expect(page.text()).not.toContain('Same part as')
})

test('creates a project from a KiCad file', async () => {
  serve({
    'POST /api/projects/match': () => json(matches),
    'POST /api/projects': () => json({}, 201),
  })
  const { page, router, button, labelled, save } = await openWithFile()
  expect(page.text()).toContain('R9')
  expect(button('Save project').attributes('disabled')).toBeDefined()

  await button('Find parts').trigger('click')
  await flushPromises()

  expect(sent('POST', '/api/projects/match').lines[2]).toEqual({
    partNumber: 'STM32C071K6U6',
    links: [linkTo('stm32c031c6u6')],
  })
  expect(page.text()).toContain('The part number is STM32C071K6U6, but the link is for STM32C031C6U6.')
  expect(page.text()).toContain('2 parts not chosen yet')
  expect(page.text()).toContain('Saving adds 1 new part to your inventory')

  await labelled('Part for U1').setValue(0)
  await labelled('Quantity per board of C5').setValue(4)
  await save()

  const project = sent('POST', '/api/projects')
  expect(project.name).toBe('Station v5')
  expect(project.lines).toEqual([
    { references: 'C1,C2', value: '10uF', footprint: 'C_0603', partNumber: 'T491', quantity: 2, unitsEach: null, partId: 'cap', newPart: null },
    { references: 'C5', value: '2,2uF', footprint: 'C_0603', partNumber: 'CL10A105', quantity: 4, unitsEach: null, partId: null, newPart: fromTme('CL10A105') },
    { references: 'U1', value: 'STM32C071', footprint: 'QFN', partNumber: 'STM32C071K6U6', quantity: 1, unitsEach: null, partId: null, newPart: fromTme('STM32C031C6U6') },
    { references: 'J1', value: 'Conn "x6"', footprint: 'Socket', partNumber: null, quantity: 1, unitsEach: null, partId: null, newPart: null },
  ])
  expect(router.currentRoute.value.path).toBe('/projects')
})

test('uses the column that the user corrects', async () => {
  serve({ 'POST /api/projects/match': () => json({ ...matches, problems: ['The app has no TME key yet.'] }) })
  const { page, button } = await openWithFile()

  const select = page.findAll('label').find((l) => l.text().startsWith('Part number'))!.find('select')
  await select.setValue(1)
  await button('Find parts').trigger('click')
  await flushPromises()

  expect(sent('POST', '/api/projects/match').lines[0].partNumber).toBe('10uF')
  expect(page.find('.notice').text()).toContain('The app has no TME key yet.')
})

test('shows the stock in the picker, and first what could replace the chosen part', async () => {
  const part = (id: string, quantityInStock: number) => ({ ...stocked, id, manufacturerPartNumber: id, quantityInStock })
  serve({
    'GET /api/projects/1': () =>
      json({
        id: '1', name: 'Station', notes: null, plannedQuantity: 0, createdAt: '', updatedAt: '',
        fixedCosts: [], phases: [], sellPrice: null, sellCurrency: null,
        lines: [
          { id: 'a', references: 'C7', value: '10uF', footprint: null, partNumber: null, quantity: 1, unitsEach: 1, part: part('CL10A', 0) },
        ],
      }),
    'GET /api/parts': () => json({ items: [part('CL10A', 0), part('0603X', 41), part('T491', 32)] }),
    'GET /api/parts/similar': () => json([part('CL10A', 0), part('0603X', 41)]),
  })
  const { page, button, labelled } = await open('/projects/1')
  await labelled('Find a part for C7').trigger('click')
  await flushPromises()

  const picker = page.find('dialog.picker')
  expect(picker.findAll('h3').map((h) => h.text())).toEqual(['Could replace CL10A', 'Search results'])
  expect(picker.findAll('li').map((item) => item.text())).toEqual([
    '0603X: Capacitor41 in stock',
    'T491: Capacitor32 in stock',
    'CL10A: Capacitor0 in stock',
  ])

  await picker.find('li button').trigger('click')
  expect(page.find('[data-label="In stock"]').text()).toBe('41')
  expect(button('Find another part')).toBeDefined()
})

test('edits a project and chooses a part for a line that had none', async () => {
  const project: Project = {
    id: '1',
    name: 'Station',
    notes: null,
    plannedQuantity: 0,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    lines: [
      { id: 'a', references: 'C1', value: null, footprint: null, partNumber: null, quantity: 1, unitsEach: 1, part: stocked },
      { id: 'b', references: 'J1', value: 'Conn', footprint: null, partNumber: null, quantity: 1, unitsEach: 1, part: null },
    ],
    fixedCosts: [{ name: 'Cables', amount: 5, currency: 'PLN' }, { name: 'Tubing', amount: 1, currency: 'PLN' }],
    phases: [],
    flow: null,
    sellPrice: 99.9,
    sellCurrency: 'PLN',
  }
  serve({
    'GET /api/projects/1': () => json(project),
    'PUT /api/projects/1': () => json(project),
    'GET /api/assembly-runs': () => json([]),
    'GET /api/settings/phases': () => json({ phases: [{ name: 'Top side', kind: 'Top' }] }),
    'GET /api/parts/similar': () => json([]),
    'GET /api/parts': () => json({ items: [{ ...stocked, id: 'conn', name: 'Connector', manufacturerPartNumber: null }] }),
  })
  const { page, button, labelled, save } = await open('/projects/1')

  await labelled('Find a part for J1').trigger('click')
  await flushPromises()
  expect(page.find('dialog.picker').text()).toContain('Choose a part for J1')
  await page.find('dialog.picker li button').trigger('click')
  await labelled('Remove C1').trigger('click')
  await labelled('Remove Tubing').trigger('click')
  await button('Costs and price').trigger('click')
  await flushPromises()
  await button('Add a fixed cost').trigger('click')
  const [name, amount] = page.findAll('fieldset.fixed-cost').at(-1)!.findAll('input')
  expect(document.activeElement).toBe(name!.element)
  await name!.setValue('Bare board')
  await amount!.setValue(3.5)
  // They start with those from Settings, because the project has no run yet.
  await button('Set phases for this project').trigger('click')
  await flushPromises()
  await button('Packaging').trigger('click')
  await save()

  const { fixedCosts, phases, sellPrice, sellCurrency } = sent('PUT', '/api/projects/1')
  expect(fixedCosts).toEqual([
    { name: 'Cables', amount: 5, currency: 'PLN' },
    { name: 'Bare board', amount: 3.5, currency: 'PLN' },
  ])
  expect(phases).toEqual([{ name: 'Top side', kind: 'Top' }, { name: 'Packaging', kind: 'Other' }])
  expect([sellPrice, sellCurrency]).toEqual([99.9, 'PLN'])
  expect(sent('PUT', '/api/projects/1').lines).toEqual([
    { references: 'J1', value: 'Conn', footprint: null, partNumber: null, quantity: 1, unitsEach: null, partId: 'conn', newPart: null },
  ])
})

test('shows one tab at a time, and opens the one with a wrong field when saving', async () => {
  serve({})
  const { page, router, button, save } = await open('/projects/new?tab=costs')
  const shown = () =>
    page.findAll<HTMLElement>('[role=tabpanel]').filter((p) => p.element.style.display !== 'none').map((p) => p.attributes('id'))
  expect(shown()).toEqual(['panel-costs'])

  await page.find('input[placeholder="Weather station"]').setValue('Lamp')
  await button('Add a fixed cost').trigger('click')
  await page.find('#tab-costs').trigger('keydown', { key: 'ArrowRight' })
  await flushPromises()
  expect(shown()).toEqual(['panel-phases'])
  expect(document.activeElement?.id).toBe('tab-phases')
  expect(router.currentRoute.value.query.tab).toBe('phases')

  await save()
  expect(shown()).toEqual(['panel-costs'])
  expect(fetchMock.mock.calls.filter(([, options]) => options?.method === 'POST')).toEqual([])
  expect(page.findAll('fieldset.fixed-cost')).toHaveLength(1)
})

test('lists how many parts and pieces a board has, and only mentions parts that are not chosen', async () => {
  const summary = { notes: null, updatedAt: '' }
  serve({
    'GET /api/projects': () =>
      json([
        { ...summary, id: '1', name: 'Station', parts: 12, linesWithoutPart: 0, piecesPerBoard: 47, sellPrice: { amount: 60, currency: 'PLN' } },
        { ...summary, id: '2', name: 'Switch', parts: 5, linesWithoutPart: 1, piecesPerBoard: 9, sellPrice: null },
      ]),
  })
  const { page } = await open('/projects')

  expect(page.findAll('th').map((th) => th.text())).toEqual(['Project', 'Different parts', 'Pieces per board', 'Sell price', 'Actions'])
  expect(page.findAll('td[data-label="Sell price"]')[1]!.text()).toBe('Not set')
  const [station, other] = page.findAll('tbody tr')
  expect(station!.findAll('td.number').map((td) => td.text())).toEqual(['12', '47', '60.00 PLN'])
  expect(station!.text()).not.toContain('not chosen')
  expect(other!.text()).toContain('1 part not chosen yet')
})

test('asks how much each piece takes of an itemized part', async () => {
  const strip = { ...stocked, id: 'strip', name: 'Pin strip', manufacturerPartNumber: null, quantityInStock: 80, packSize: 40, unit: 'pins' }
  serve({
    'GET /api/parts': () => json({ items: [strip] }),
    'GET /api/parts/similar': () => json([]),
    'POST /api/projects': () => json({ id: '1' }, 201),
    'GET /api/projects': () => json([]),
  })
  const { page, button, labelled, save } = await open('/projects/new')
  await page.find('input[placeholder="Weather station"]').setValue('Altimeter')
  await button('Add a part').trigger('click')
  await flushPromises()
  expect(page.find('dialog.picker li').text()).toContain('80 pins in stock')
  await page.find('dialog.picker li button').trigger('click')

  const each = labelled('pins for each piece of row 1')
  expect(each.attributes()).toMatchObject({ required: '', max: '40' })
  await each.setValue(6)
  await save()

  expect(sent('POST', '/api/projects').lines).toMatchObject([{ quantity: 1, unitsEach: 6, partId: 'strip' }])
})
