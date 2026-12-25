import { expect, test } from '@playwright/test'

const board = {
  footprints: [
    { ref: 'C1', layer: 'F', bbox: { size: [3, 1.5] }, pads: [{ pos: [0, 0] }, { pos: [2, 0] }] },
    { ref: 'C2', layer: 'F', bbox: { size: [3, 1.5] }, pads: [{ pos: [0, 5] }, { pos: [2, 5] }] },
    { ref: 'C3', layer: 'B', bbox: { size: [3, 1.5] }, pads: [{ pos: [0, 9] }, { pos: [2, 9] }] },
  ],
  bom: { skipped: [] },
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
      data: { name: `Assembly board ${id}`, lines: [{ quantity: 3, references: 'C1,C2,C3', partId: part.id }] },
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
  await page.getByRole('button', { name: 'Start run' }).click()

  await expect(page.getByRole('heading', { name: `2 × ${part.name}` })).toBeVisible()
  await expect(page.getByText('Expected cost of parts: 1.50 EUR, 0.75 EUR per board.')).toBeVisible()
  await page.keyboard.press('Space')
  await expect(page.getByText('Board 2', { exact: true })).toBeVisible()
  await page.keyboard.press('Space')
  await expect(page.getByText('The top side is done on every board.')).toBeVisible()
  expect(await stock()).toBe(6)

  await page.getByRole('button', { name: /^Test/ }).click()
  await page.getByRole('button', { name: 'Set aside' }).first().click()
  await page.getByRole('button', { name: /^Bottom side/ }).click()
  await page.getByRole('button', { name: 'Placed (Space)' }).click()
  await expect(page.getByText('The bottom side is done on every board.')).toBeVisible()
  expect(await stock()).toBe(5)
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect(page.getByRole('button', { name: 'Placed (Space)' })).toBeVisible()
  expect(await stock()).toBe(6)

  // The run is still there later.
  await page.goto('/assembly')
  const row = page.getByRole('row').filter({ hasText: project.name })
  await expect(row).toContainText('0 of 2 finished, 1 set aside')
  await expect(row).toContainText('1.00 EUR')

  await page.request.delete(`/api/projects/${project.id}`)
  await page.request.delete(`/api/parts/${part.id}`)
})
