import { prepareZXingModule, writeBarcode } from 'zxing-wasm/writer'
import wasmUrl from 'zxing-wasm/writer/zxing_writer.wasm?url'

// The app's own copy. Without this, the library downloads the file from a public server.
prepareZXingModule({ overrides: { locateFile: () => wasmUrl } })

/** Draws a QR code, as the address of an SVG picture. */
export async function drawCode(text: string): Promise<string> {
  const { svg, error } = await writeBarcode(text, { format: 'QRCode' })
  if (!svg) throw new Error(error)
  return `data:image/svg+xml,${encodeURIComponent(svg)}`
}
