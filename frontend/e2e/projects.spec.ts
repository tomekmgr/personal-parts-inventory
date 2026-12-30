import { expect, test } from '@playwright/test'

test('creates a project from a KiCad file and removes it', async ({ page }) => {
  const name = `Test board ${Date.now()}`
  await page.goto('/')
  await page.getByRole('button', { name: 'Build', exact: true }).click()
  await page.getByRole('link', { name: 'Projects' }).click()
  await page.getByRole('link', { name: 'New project' }).click()

  // Without part numbers or links, nothing needs to be looked up at TME.
  await page.getByLabel('CSV file').setInputFiles({
    name: `${name}.csv`,
    mimeType: 'text/csv',
    buffer: Buffer.from('"Reference","Value","Qty","DNP"\n"C1,C2","10uF","2",""\n"R1","1k","1","DNP"\n'),
  })
  await page.getByRole('button', { name: 'Find parts' }).click()
  await expect(page.getByText('1 part not chosen yet')).toBeVisible()
  await expect(page.getByLabel('Quantity per board of C1,C2')).toHaveValue('2')
  await page.getByRole('button', { name: 'Save project' }).click()

  await page.getByRole('link', { name }).click()
  await expect(page.getByLabel('References of row 1')).toHaveValue('C1,C2')
  // The button to save stays in view at the end of the page.
  await page.setViewportSize({ width: 1280, height: 400 })
  await page.getByRole('button', { name: 'Add a part' }).scrollIntoViewIfNeeded()
  await page.mouse.wheel(0, 2000)
  await expect(page.getByRole('heading', { name: 'Edit project' })).toBeInViewport()
  await expect(page.getByRole('button', { name: 'Save project' })).toBeInViewport()

  await page.getByRole('tab', { name: 'Costs and price' }).click()
  await expect(page.getByLabel('References of row 1')).toBeHidden()
  await page.getByRole('button', { name: 'Add a fixed cost' }).click()
  await page.getByLabel('Name', { exact: true }).last().fill('Cables')
  // The cost is still empty. Saving from another tab goes to it.
  await page.getByRole('tab', { name: 'Phases' }).click()
  await page.getByRole('button', { name: 'Save project' }).click()
  await expect(page.getByLabel('Cost per board')).toBeFocused()
  await page.getByLabel('Cost per board').fill('5')
  await page.getByLabel('Sell price').fill('30')
  await page.getByRole('button', { name: 'Save project' }).click()
  // Saving ends on the list of projects, so don't leave the page before that.
  await expect(page).toHaveURL(/\/projects$/)
  await page.getByRole('link', { name: 'Dashboard' }).click()
  const row = page.getByRole('row').filter({ has: page.getByRole('link', { name }) })
  await expect(row.getByText('5.00 PLN per board')).toBeVisible()
  await expect(row.getByText('at most 25.00 PLN profit')).toBeVisible()
  await page.getByRole('button', { name: 'Build', exact: true }).click()
  await page.getByRole('link', { name: 'Projects' }).click()

  await page.getByRole('button', { name: `Remove ${name}` }).click()
  await page.getByRole('button', { name: 'Remove project' }).click()
  await expect(page.getByRole('link', { name })).toHaveCount(0)
})
