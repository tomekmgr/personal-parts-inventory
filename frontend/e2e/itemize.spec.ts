import { expect, test } from '@playwright/test'

test('cuts pins from a strip for a project, and throws away what is too short', async ({ page }) => {
  const id = Date.now()
  const strip = `Pin strip ${id}`
  const project = `Altimeter ${id}`

  await page.goto('/parts/new')
  await page.getByLabel('Name', { exact: true }).fill(strip)
  await page.getByLabel('Quantity in stock').fill('2')
  await page.getByLabel('Average cost per piece').fill('2')
  await page.getByLabel('Cost currency').fill('PLN')
  await page.getByRole('button', { name: 'Save part' }).click()
  await page.getByRole('link', { name: strip }).click()

  await page.getByRole('button', { name: 'Itemize this part' }).click()
  await page.getByLabel('One bought piece gives').fill('40')
  await page.getByLabel('Unit', { exact: true }).fill('pins')
  await page.getByRole('button', { name: 'Save itemizing' }).click()
  await expect(page.getByLabel('Quantity in stock (pins)')).toHaveValue('80')
  await expect(page.getByText('You have 2 whole.')).toBeVisible()

  await page.goto('/projects/new')
  await page.getByLabel('Name', { exact: true }).fill(project)
  await page.getByRole('button', { name: 'Add a part' }).click()
  await page.getByRole('dialog').getByRole('searchbox').fill(strip)
  await page.getByRole('dialog').getByRole('button', { name: strip }).click()
  await page.getByLabel('pins for each piece').fill('6')
  await page.getByRole('button', { name: 'Save project' }).click()
  await expect(page).toHaveURL(/\/projects$/)

  await page.getByRole('link', { name: 'Dashboard' }).click()
  const row = page.getByRole('row').filter({ has: page.getByRole('link', { name: project }) })
  // 80 pins would be enough for 13, but each strip gives only 6 pieces.
  await expect(row.getByRole('cell').nth(1)).toHaveText('12')
  await row.getByRole('spinbutton').fill('13')
  await row.getByRole('spinbutton').press('Enter')
  await row.getByText('1 part missing').click()
  await expect(row.getByText('1 × 40 pins missing. 78 pins needed, 80 available')).toBeVisible()

  await page.getByRole('button', { name: 'Build', exact: true }).click()
  await page.getByRole('link', { name: 'Projects' }).click()
  await page.getByRole('button', { name: `Remove ${project}` }).click()
  await page.getByRole('button', { name: 'Remove project' }).click()
  await expect(page.getByRole('link', { name: project })).toHaveCount(0)
  await page.goto(`/parts?search=${id}`)
  await page.getByRole('button', { name: `Remove ${strip}` }).click()
  await page.getByRole('button', { name: 'Remove part' }).click()
  await expect(page.getByRole('link', { name: strip })).toHaveCount(0)
})
