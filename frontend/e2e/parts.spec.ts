import { expect, test } from '@playwright/test'

test('a part can be added, found, edited and removed', async ({ page }) => {
  // The app keeps its data between runs, so use a name that is new each time.
  const name = `NE555 timer ${Date.now()}`
  const row = page.getByRole('row').filter({ hasText: name })

  await page.goto('/parts')
  await page.getByRole('link', { name: 'Add part' }).click()
  await page.getByLabel('Name', { exact: true }).fill(name)
  await page.getByLabel('Quantity in stock').fill('12')
  await page.getByLabel('Location').fill('Drawer 3')

  await page.getByRole('button', { name: 'Add vendor' }).click()
  const first = page.getByRole('group', { name: 'Vendor 1' })
  await first.getByLabel('Vendor', { exact: true }).fill('Mouser')
  await first.getByLabel('SKU').fill('595-NE555P')
  await first.getByLabel('Unit price').fill('0.4321')
  await first.getByLabel('Currency').fill('EUR')
  await page.getByRole('button', { name: 'Add vendor' }).click()
  await page.getByRole('group', { name: 'Vendor 2' }).getByLabel('Vendor', { exact: true }).fill('TME')
  await page.getByRole('button', { name: 'Save part' }).click()

  await page.getByLabel('Search parts').fill(name)
  await expect(page.getByRole('status')).toHaveText('1 part')
  await expect(row).toContainText('Mouser, TME')
  await expect(row).toContainText('12')

  await row.getByRole('link', { name }).click()
  await expect(first.getByLabel('Unit price')).toHaveValue('0.4321')
  await page.getByLabel('Quantity in stock').fill('7')
  await page.getByRole('button', { name: 'Remove vendor TME' }).click()
  await page.getByRole('button', { name: 'Save part' }).click()

  await expect(row.getByRole('cell', { name: '7', exact: true })).toBeVisible()
  await expect(row).not.toContainText('TME')

  await row.getByRole('button', { name: `Remove ${name}` }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Remove part' }).click()
  await expect(row).toHaveCount(0)
})
