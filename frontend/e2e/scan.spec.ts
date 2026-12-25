import { expect, test } from '@playwright/test'
import { readFileSync } from 'node:fs'
import { createRequire } from 'node:module'
import { prepareZXingModule, writeBarcode } from 'zxing-wasm/writer'

// Read from the installed package. Without this, the library downloads the file.
const wasm = readFileSync(createRequire(import.meta.url).resolve('zxing-wasm/writer/zxing_writer.wasm'))
prepareZXingModule({ overrides: { wasmBinary: new Uint8Array(wasm).buffer } })

test('scan a bag from a photo, and get a warning the second time', async ({ page }) => {
  const number = `SCAN-${Date.now()}`
  const { image } = await writeBarcode(
    `QTY:100 PN:${number} PO:${number}/3 MFR:WALSIN MPN:${number} CoO:CN RoHS https://www.tme.eu/details/${number}`,
    { format: 'QRCode', scale: 6 },
  )
  const photo = { name: 'bag.png', mimeType: 'image/png', buffer: Buffer.from(await image!.arrayBuffer()) }

  await page.goto('/scan')
  await page.getByLabel('Take or choose a photo').setInputFiles(photo)
  await expect(page.getByRole('heading', { name: number })).toBeVisible({ timeout: 20_000 })
  await expect(page.getByLabel('Pieces in the bag')).toHaveValue('100')
  await page.getByLabel('Already used').fill('5')
  await page.getByLabel('Location').fill('Drawer 3')
  await page.getByRole('button', { name: 'Add 95 to stock' }).click()
  await expect(page.getByText('95 in stock · Drawer 3')).toBeVisible()

  await page.getByLabel('Take or choose a photo').setInputFiles(photo)
  await expect(page.getByText('You already added this bag')).toBeVisible()
  await page.getByRole('button', { name: "Don't add" }).click()

  await page.goto('/parts')
  await page.getByLabel('Search parts').fill(number)
  await page.getByRole('button', { name: `Remove ${number}` }).click()
  await page.getByRole('button', { name: 'Remove part' }).click()
  await expect(page.getByRole('link', { name: number })).toBeHidden()
})
