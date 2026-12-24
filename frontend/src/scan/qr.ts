import { prepareZXingModule, readBarcodes } from 'zxing-wasm/reader'
import wasmUrl from 'zxing-wasm/reader/zxing_reader.wasm?url'

// The app's own copy. Without this, the library downloads the file from a public server.
prepareZXingModule({ overrides: { locateFile: () => wasmUrl } })

// Phones have photos larger than some browsers can draw. A label's code is still sharp at this size.
const maxSide = 4000

const canvas = document.createElement('canvas')

/** Returns the texts of the QR codes in a picture. */
export async function readCodes(picture: HTMLVideoElement | ImageBitmap): Promise<string[]> {
  const [width, height] =
    picture instanceof HTMLVideoElement
      ? [picture.videoWidth, picture.videoHeight]
      : [picture.width, picture.height]
  if (!width || !height) return []

  const scale = Math.min(1, maxSide / Math.max(width, height))
  canvas.width = Math.round(width * scale)
  canvas.height = Math.round(height * scale)
  const context = canvas.getContext('2d', { willReadFrequently: true })!
  context.drawImage(picture, 0, 0, canvas.width, canvas.height)
  const codes = await readBarcodes(context.getImageData(0, 0, canvas.width, canvas.height), {
    formats: ['QRCode'],
  })
  return codes.filter((code) => code.isValid && code.text).map((code) => code.text)
}

export async function readPhoto(photo: File): Promise<string[]> {
  const picture = await createImageBitmap(photo)
  try {
    return await readCodes(picture)
  } finally {
    picture.close()
  }
}
