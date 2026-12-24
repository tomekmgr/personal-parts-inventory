import { expect, test } from '@playwright/test'

test('creates a project from a KiCad file and removes it', async ({ page }) => {
  const name = `Test board ${Date.now()}`
  await page.goto('/')
  await page.getByRole('link', { name: 'Projects' }).click()
  await page.getByRole('link', { name: 'New project' }).click()

  // Without part numbers or links, nothing needs to be looked up at TME.
  await page.getByLabel('CSV file').setInputFiles({
    name: `${name}.csv`,
    mimeType: 'text/csv',
    buffer: Buffer.from('"Reference","Value","Qty","DNP"\n"C1,C2","10uF","2",""\n"R1","1k","1","DNP"\n'),
  })
  await page.getByRole('button', { name: 'Find parts' }).click()
  await expect(page.getByText('1 line has no part yet')).toBeVisible()
  await expect(page.getByLabel('Quantity per board of C1,C2')).toHaveValue('2')
  await page.getByRole('button', { name: 'Save project' }).click()

  await page.getByRole('link', { name }).click()
  await expect(page.getByLabel('References of line 1')).toHaveValue('C1,C2')
  await page.getByRole('link', { name: 'Cancel' }).click()

  await page.getByRole('button', { name: `Remove ${name}` }).click()
  await page.getByRole('button', { name: 'Remove project' }).click()
  await expect(page.getByRole('link', { name })).toHaveCount(0)
})
