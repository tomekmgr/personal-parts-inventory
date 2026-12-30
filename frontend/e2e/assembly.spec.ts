import { expect, test } from '@playwright/test'

const board = {
  footprints: [
    { ref: 'C1', layer: 'F', bbox: { size: [3, 1.5] }, pads: [{ pos: [0, 0] }, { pos: [2, 0] }] },
    { ref: 'C2', layer: 'F', bbox: { size: [3, 1.5] }, pads: [{ pos: [0, 5] }, { pos: [2, 5] }] },
    { ref: 'C3', layer: 'B', bbox: { size: [3, 1.5] }, pads: [{ pos: [0, 9] }, { pos: [2, 9] }] },
  ],
  bom: { skipped: [] },
}

/** The same board, with what it takes to draw it. */
const drawnBoard = {
  ...board,
  footprints: board.footprints.map((footprint) => ({
    ...footprint,
    bbox: { size: [3, 1.5], pos: footprint.pads[0]!.pos, relpos: [-0.5, -0.75], angle: 0 },
    pads: footprint.pads.map((pad) => ({ ...pad, size: [1, 1], shape: 'rect', type: 'smd', layers: [footprint.layer] })),
  })),
  edges_bbox: { minx: -2, miny: -2, maxx: 6, maxy: 12 },
  edges: [],
  drawings: { silkscreen: { F: [], B: [] } },
}

test('builds boards from an iBOM file and takes the parts out of stock', async ({ page }) => {
  const id = Date.now()
  const part = await (
    await page.request.post('/api/parts', {
      data: { name: `Assembly part ${id}`, quantityInStock: 10, averageCost: 0.25, costCurrency: 'EUR', vendors: [] },
    })
  ).json()
  const project = await (
    await page.request.post('/api/projects', {
      data: { name: `Assembly board ${id}`, lines: [
        { quantity: 3, references: 'C1,C2,C3', partId: part.id },
        { quantity: 1, value: 'Box' },
      ] },
    })
  ).json()
  const stock = async () => (await (await page.request.get(`/api/parts/${part.id}`)).json()).quantityInStock

  await page.goto('/assembly/new')
  await page.getByLabel('Project').selectOption(project.name)
  await page.getByLabel('Boards to build').fill('2')
  await page.getByLabel('iBOM file').setInputFiles({
    name: 'ibom.html',
    mimeType: 'text/html',
    buffer: Buffer.from(`<script>\nvar pcbdata = ${JSON.stringify(board)}\n</script>`),
  })
  await page.getByRole('group', { name: 'Add a phase' }).getByRole('button', { name: 'Packaging' }).click()
  await expect(page.getByLabel('1 × Box')).toHaveValue(/^new/)
  await page.getByRole('button', { name: 'Start run' }).click()

  await expect(page.getByRole('heading', { name: `2 × ${part.name}` })).toBeVisible()
  await expect(page.getByText('Expected cost of parts: 1.50 EUR, 0.75 EUR per board.')).toBeVisible()
  await page.keyboard.press('Space')
  await expect(page.getByText('Board 2', { exact: true })).toBeVisible()
  await page.keyboard.press('Space')
  await expect(page.getByText('Top side is done on every board.')).toBeVisible()
  expect(await stock()).toBe(6)

  await page.getByRole('button', { name: /^Test/ }).click()
  await page.getByRole('button', { name: 'Set aside' }).first().click()
  await page.getByRole('button', { name: /^Bottom side/ }).click()
  await page.getByRole('button', { name: 'Placed (Space)' }).click()
  await expect(page.getByText('Bottom side is done on every board.')).toBeVisible()
  expect(await stock()).toBe(5)
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect(page.getByRole('button', { name: 'Placed (Space)' })).toBeVisible()
  expect(await stock()).toBe(6)

  // The last phase packs the board, which finishes it.
  await page.getByRole('button', { name: 'Placed (Space)' }).click()
  await page.getByRole('button', { name: /^Test/ }).click()
  await page.getByRole('button', { name: 'Works' }).last().click()
  await page.getByRole('button', { name: /^Packaging/ }).click()
  await expect(page.getByRole('heading', { name: '1 × Box' })).toBeVisible()
  await page.getByRole('button', { name: 'Placed (Space)' }).click()
  await expect(page.getByText('Packaging is done on every board.')).toBeVisible()

  // The run is still there later.
  await page.getByRole('button', { name: 'Save and close' }).click()
  await expect(page.getByText(`${project.name} is saved.`)).toBeVisible()
  const row = page.getByRole('row').filter({ hasText: project.name })
  await expect(row).toContainText('1 of 2 finished, 1 set aside')
  await expect(row).toContainText('1.25 EUR')

  // The finished board is in stock, at the cost of its parts. The one that was set aside isn't.
  await page.getByRole('button', { name: 'Build', exact: true }).click()
  await page.getByRole('link', { name: 'Finished', exact: true }).click()
  const group = page.locator('details').filter({ hasText: project.name })
  await expect(group.locator('summary')).toContainText('1 board, 0.75 EUR')
  if ((await group.getAttribute('open')) === null) await group.locator('summary').click()
  await group.getByRole('button', { name: 'Take out' }).click()
  await page.getByLabel('Reason').selectOption('Own use')
  await page.getByRole('dialog').getByRole('button', { name: 'Take out' }).click()
  await expect(group).toHaveCount(1)
  await expect(group.locator('summary')).toContainText('Left without a sale')

  await page.request.delete(`/api/projects/${project.id}`)
  await page.request.delete(`/api/parts/${part.id}`)
})

test('changes the mount order by dragging', async ({ page }) => {
  const name = `Drag board ${Date.now()}`
  const lines = ['R1', 'R2', 'R3', 'R4'].map((references) => ({ references, value: `Value ${references}`, quantity: 1 }))
  const project = await (await page.request.post('/api/projects', { data: { name, lines } })).json()
  const run = await (
    await page.request.post('/api/assembly-runs', {
      data: { projectId: project.id, boards: 1, phases: [{ name: 'Top side', kind: 'Top' }], steps: lines.map((line) => ({ ...line, phase: 0 })) },
    })
  ).json()
  const rows = page.locator('.steps li')

  await page.goto(`/assembly/${run.id}`)
  await expect(rows).toHaveCount(4)
  const last = (await rows.nth(3).boundingBox())!
  const saved = page.waitForResponse((response) => response.request().method() === 'PUT')
  await rows.nth(0).locator('.step').hover()
  await page.mouse.down()
  await page.mouse.move(last.x + 100, last.y + last.height - 5, { steps: 5 })
  await page.mouse.up()
  await saved
  await expect(rows).toContainText(['R2', 'R3', 'R4', 'R1'])
  await page.reload()
  await expect(rows).toContainText(['R2', 'R3', 'R4', 'R1'])

  await page.request.delete(`/api/assembly-runs/${run.id}`)
  await page.request.delete(`/api/projects/${project.id}`)
})

test('fits a run in the window of a laptop', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 600 })
  const name = `Laptop board ${Date.now()}`
  const lines = Array.from({ length: 20 }, (_, index) => ({ references: `R${index + 1}`, value: `Value ${index + 1}`, quantity: 1 }))
  const project = await (await page.request.post('/api/projects', { data: { name, lines } })).json()
  const run = await (
    await page.request.post('/api/assembly-runs', {
      data: { projectId: project.id, boards: 5, phases: [{ name: 'Top side', kind: 'Top' }], steps: lines.map((line) => ({ ...line, phase: 0 })) },
    })
  ).json()

  await page.goto(`/assembly/${run.id}`)
  for (const button of ['Save and close', 'Placed (Space)', 'The rest of board 1 is placed'])
    await expect(page.getByRole('button', { name: button })).toBeInViewport({ ratio: 1 })
  expect(await page.evaluate(() => document.documentElement.scrollHeight)).toBe(600)

  // The list follows the current step.
  const current = page.locator('.steps .selected')
  for (let index = 1; index <= 12; index++) {
    await expect(current).toContainText(`R${index}`)
    await expect(current).toBeInViewport({ ratio: 1 })
    await page.keyboard.press('Space')
  }

  await page.request.delete(`/api/assembly-runs/${run.id}`)
  await page.request.delete(`/api/projects/${project.id}`)
})

test('keeps the flow of a run in the project when the run is gone', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 641 })
  const name = `Flow board ${Date.now()}`
  const lines = ['C1', 'C2', 'C3'].map((references) => ({ references, value: `Value ${references}`, quantity: 1 }))
  const project = await (await page.request.post('/api/projects', { data: { name, lines } })).json()
  const rows = page.locator('.steps li')

  await page.goto('/assembly/new')
  await page.getByLabel('Project').selectOption(name)
  await page.getByLabel('iBOM file').setInputFiles({
    name: 'ibom.html',
    mimeType: 'text/html',
    buffer: Buffer.from(`<script>\nvar pcbdata = ${JSON.stringify(drawnBoard)}\n</script>`),
  })
  await page.getByRole('button', { name: 'Start run' }).click()
  await expect(rows).toContainText(['C1', 'C2'])
  await page.getByRole('button', { name: 'Move Value C2 up' }).click()
  await expect(rows).toContainText(['C2', 'C1'])
  await page.getByRole('button', { name: 'Save to project' }).click()
  await expect(page.getByRole('button', { name: 'Saved to project' })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollHeight)).toBe(641)

  // Changes the phases while the run is open, and saves that too.
  await page.getByRole('button', { name: 'Edit phases' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Name of phase 1').fill('Front')
  await dialog.getByRole('button', { name: 'Remove Bottom side' }).click()
  await dialog.getByRole('button', { name: 'Packaging' }).click()
  await dialog.getByLabel('1 step of Bottom side goes to').selectOption('Packaging')
  await dialog.getByRole('button', { name: 'Save phases' }).click()
  await expect(dialog).toBeHidden()
  await expect(page.getByRole('group', { name: 'Phase' }).getByRole('button')).toContainText(['Front', 'Test', 'Packaging'])
  await expect(rows).toContainText(['C2', 'C1'])
  await page.getByRole('button', { name: 'Save to project' }).click()
  await expect(page.getByRole('button', { name: 'Saved to project' })).toBeVisible()

  // Tries another order, and doesn't save it.
  await page.getByRole('button', { name: 'Move Value C1 up' }).click()
  await expect(rows).toContainText(['C1', 'C2'])
  await expect(page.getByRole('button', { name: 'Save to project' })).toBeEnabled()
  await page.request.delete(`/api/assembly-runs/${page.url().split('/').at(-1)}`)

  await page.goto('/assembly/new')
  await page.getByLabel('Project').selectOption(name)
  await expect(page.getByText('that you saved to the project on')).toBeVisible()
  await page.getByRole('button', { name: 'Start run' }).click()
  await expect(rows).toContainText(['C2', 'C1'])
  await expect(page.locator('.bench svg')).toBeVisible()
  await page.getByRole('button', { name: /^Packaging/ }).click()
  await expect(rows).toContainText(['C3'])

  await page.request.delete(`/api/projects/${project.id}`)
})

test('starts runs with the phases of the project', async ({ page }) => {
  const name = `Phases board ${Date.now()}`
  const project = await (
    await page.request.post('/api/projects', { data: { name, lines: [{ references: 'C1', value: '100n', quantity: 1 }] } })
  ).json()

  await page.goto(`/projects/${project.id}`)
  await page.getByRole('tab', { name: 'Phases' }).click()
  await page.getByRole('button', { name: 'Set phases for this project' }).click()
  await page.getByRole('button', { name: 'Remove Test' }).click()
  await page.getByRole('group', { name: 'Add a phase' }).getByRole('button', { name: 'Packaging' }).click()
  await page.getByRole('button', { name: 'Save project' }).click()
  await expect(page).toHaveURL(/\/projects$/)

  await page.goto('/assembly/new')
  await page.getByLabel('Project').selectOption(name)
  await page.getByLabel('iBOM file').setInputFiles({
    name: 'ibom.html',
    mimeType: 'text/html',
    buffer: Buffer.from(`<script>\nvar pcbdata = ${JSON.stringify(board)}\n</script>`),
  })
  const phases = page.getByRole('group', { name: 'Phases, in the order you work' }).locator('li input')
  await expect(phases).toHaveCount(3)
  const names = await phases.evaluateAll((inputs) => inputs.map((input) => (input as HTMLInputElement).value))
  expect(names.at(-1)).toBe('Packaging')
  expect(names).not.toContain('Test')

  await page.request.delete(`/api/projects/${project.id}`)
})
