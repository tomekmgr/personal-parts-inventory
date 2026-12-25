import { expect, test } from '@playwright/test'

test('print a location label, scan it and recount the part', async ({ page }) => {
  const name = `Counted ${Date.now()}`
  const location = `Drawer ${Date.now()}.5/A`
  await page.goto('/parts/new')
  await page.getByLabel('Name', { exact: true }).fill(name)
  await page.getByLabel('Quantity in stock').fill('100')
  await page.getByLabel('Location').fill(location)
  await page.getByRole('button', { name: 'Save part' }).click()
  await expect(page).toHaveURL(/\/parts$/)

  await page.getByRole('link', { name: 'Locations' }).click()
  await page.getByRole('button', { name: 'Select none' }).click()
  await page.getByLabel(`Print a label for ${location}`).check()
  const label = page.locator('.label')
  await expect(label).toHaveCount(1)
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByRole('heading', { name: 'Locations' })).toBeHidden()
  const photo = { name: 'label.png', mimeType: 'image/png', buffer: await label.screenshot() }
  await page.emulateMedia({ media: null })

  await page.goto('/scan')
  await page.getByLabel('Take or choose a photo').setInputFiles(photo)
  await expect(page.getByRole('heading', { name: location })).toBeVisible({ timeout: 20_000 })
  // The server has to answer this address too, because a phone's camera app opens it directly.
  await page.reload()
  await page.getByLabel(`Counted pieces of ${name}`).fill('87')
  await page.getByRole('button', { name: 'Save count' }).click()
  await expect(page.getByText('87 in stock')).toBeVisible()

  await page.goto('/parts')
  await page.getByLabel('Search parts').fill(name)
  await page.getByRole('button', { name: `Remove ${name}` }).click()
  await page.getByRole('button', { name: 'Remove part' }).click()
  await expect(page.getByRole('link', { name })).toBeHidden()
})
