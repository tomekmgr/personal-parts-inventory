import { expect, test } from '@playwright/test'

test('uses a similar part from stock instead of a missing one', async ({ page }) => {
  const id = Date.now()
  const name = `Capacitor: ceramic; 10uF; 16V; X5R; ${id}`
  const create = async (manufacturerPartNumber: string, quantityInStock: number) =>
    (
      await page.request.post('/api/parts', {
        data: { name, manufacturerPartNumber, package: '0603', quantityInStock, vendors: [] },
      })
    ).json()
  const needed = await create(`CL10A-${id}`, 0)
  const similar = await create(`0603X-${id}`, 41)
  const project = await (
    await page.request.post('/api/projects', {
      data: { name: `Test board ${id}`, lines: [{ references: 'C7', quantity: 3, partId: needed.id }] },
    })
  ).json()

  // The picker shows how many there are of each.
  await page.goto(`/projects/${project.id}`)
  await page.getByRole('button', { name: 'Find a part for C7' }).click()
  const choice = page.getByRole('dialog').getByRole('button', { name: similar.manufacturerPartNumber })
  await expect(choice).toContainText('41 in stock')

  await page.goto('/')
  const row = page.getByRole('row').filter({ has: page.getByRole('link', { name: project.name }) })
  await expect(row.getByRole('cell').nth(1)).toHaveText('0')
  await page
    .getByRole('button', {
      name: `Use ${similar.manufacturerPartNumber} as a substitute for ${needed.manufacturerPartNumber}`,
    })
    .click()
  await expect(row.getByRole('cell').nth(1)).toHaveText('13')

  // Both parts know about it, and either page can take it back.
  await page.goto(`/parts/${needed.id}`)
  await page.getByRole('link', { name: similar.manufacturerPartNumber }).click()
  await expect(page.getByLabel('Manufacturer part number')).toHaveValue(similar.manufacturerPartNumber)
  await page.getByRole('button', { name: `${needed.manufacturerPartNumber} is not a substitute` }).click()
  await expect(
    page.getByRole('button', { name: `Use ${needed.manufacturerPartNumber} as a substitute` }),
  ).toBeVisible()

  await page.request.delete(`/api/projects/${project.id}`)
  await page.request.delete(`/api/parts/${needed.id}`)
  await page.request.delete(`/api/parts/${similar.id}`)
})
