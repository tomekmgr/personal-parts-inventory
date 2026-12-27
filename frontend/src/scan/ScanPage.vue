<script setup lang="ts">
import { CameraIcon, ImageIcon, PackagePlusIcon, RotateCwIcon, XIcon } from '@lucide/vue'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import { ApiError, messagesOf, readBag, receiveBag, type Part, type ScannedBag } from '../api'
import { listedPrice } from '../cost'
import VatNote from '../settings/VatNote.vue'
import { locationIn, locationPath } from '../locations/address'
import { amountText } from '../parts/units'

const router = useRouter()

const video = useTemplateRef<HTMLVideoElement>('video')
const heading = useTemplateRef<HTMLElement>('heading')
const errorBox = useTemplateRef<HTMLElement>('errorBox')

const camera = ref<'off' | 'starting' | 'on'>('off')
const cameraProblem = ref('')
const busy = ref<'photo' | 'read' | 'save' | null>(null)
const errors = ref<string[]>([])
/** What the page shows while it looks up a code, instead of the camera. */
const searching = ref('')
/** The code whose lookup failed for a reason that may pass, such as a lost connection. */
const failedCode = ref('')
const bag = ref<ScannedBag | null>(null)
const quantity = ref<number | ''>('')
const used = ref<number | ''>('')
const location = ref('')
const unitPrice = ref<number | ''>('')
const currency = ref('')
const added = ref<{ key: number; quantity: number; part: Part }[]>([])

const known = computed(() => bag.value?.existing ?? bag.value?.newPart ?? null)
/** What is left in the bag. Null while the numbers don't make sense. */
const left = computed(() => {
  const amount = Number(quantity.value) - Number(used.value)
  return amount > 0 ? amount : null
})
const repeated = computed(() => bag.value?.receivedBefore[0] ?? null)

/** The text of the code that is on the screen. */
let text = ''
/** A code that was dealt with, and when the camera last saw it. The bag usually stays in view for a while. */
let handled = { text: '', seenAt: 0 }
let stream: MediaStream | undefined
let timer: ReturnType<typeof setTimeout> | undefined
let closed = false
let lookup: AbortController | undefined

async function startCamera() {
  stopCamera()
  cameraProblem.value = ''
  // Browsers hide the camera from pages that don't use HTTPS.
  if (!navigator.mediaDevices?.getUserMedia) {
    cameraProblem.value = window.isSecureContext
      ? "This browser can't use the camera here. Take a photo of the label instead."
      : 'The live camera only works when you open the app over HTTPS. Take a photo of the label instead.'
    return
  }
  camera.value = 'starting'
  try {
    const started = await navigator.mediaDevices.getUserMedia({
      audio: false,
      video: { facingMode: 'environment', width: { ideal: 1920 }, height: { ideal: 1080 } },
    })
    if (closed) {
      started.getTracks().forEach((track) => track.stop())
      return
    }
    stream = started
    // The phone takes the camera away when it is locked or another app needs it.
    started.getVideoTracks()[0]?.addEventListener('ended', stopCamera)
    video.value!.srcObject = started
    await video.value!.play()
    camera.value = 'on'
    void look()
  } catch (error) {
    stopCamera()
    if (closed) return
    const name = error instanceof DOMException ? error.name : ''
    cameraProblem.value =
      name === 'NotAllowedError'
        ? 'The camera is blocked. Allow it for this page in the browser, or take a photo of the label.'
        : name === 'NotFoundError'
          ? 'This device has no camera. Open this page on your phone, or choose a photo of the label.'
          : "The camera didn't start. Close other apps that use it and try again, or take a photo of the label."
  }
}

function stopCamera() {
  clearTimeout(timer)
  stream?.getTracks().forEach((track) => track.stop())
  stream = undefined
  camera.value = 'off'
}

/** Looks for a code in the camera's picture, again and again until the page closes. */
async function look() {
  const current = stream
  if (!bag.value && !busy.value && video.value) {
    try {
      const { readCodes } = await import('./qr')
      const [code] = await readCodes(video.value)
      if (code && !bag.value && !busy.value && stream === current && !isHandled(code)) await read(code)
    } catch {
      if (!closed) cameraProblem.value = "The app couldn't read the camera's picture. Reload the page, then try again."
    }
  }
  if (stream && stream === current) timer = setTimeout(look, 150)
}

function isHandled(code: string) {
  const now = Date.now()
  if (code !== handled.text || now - handled.seenAt > 3000) return false
  handled.seenAt = now
  return true
}

async function readFile(event: Event) {
  const input = event.target as HTMLInputElement
  const photo = input.files?.[0]
  if (!photo) return
  busy.value = 'photo'
  errors.value = []
  failedCode.value = ''
  let code: string | undefined
  try {
    const { readPhoto } = await import('./qr')
    ;[code] = await readPhoto(photo)
    if (!code) await fail(['No QR code found. Hold the phone closer, and keep the label flat and in focus.'])
  } catch {
    await fail(["The app couldn't open this photo. Try another one."])
  } finally {
    input.value = ''
    busy.value = null
  }
  if (code) await read(code)
}

async function read(code: string) {
  text = code
  busy.value = 'read'
  errors.value = []
  failedCode.value = ''
  navigator.vibrate?.(60)
  const place = locationIn(code)
  if (place) {
    searching.value = `Opening ${place}…`
    await router.push(locationPath(place))
    return
  }
  const number = partNumberIn(code)
  searching.value = number ? `Looking up ${number}…` : 'Looking up the code…'
  const current = (lookup = new AbortController())
  try {
    const scanned = await readBag(code, current.signal)
    if (closed || current.signal.aborted) return
    bag.value = scanned
    quantity.value = scanned.label.quantity ?? ''
    used.value = ''
    location.value = scanned.existing?.location ?? ''
    const usual = scanned.existing?.costCurrency
    currency.value = usual ?? scanned.price?.currency ?? listedPrice((scanned.existing ?? scanned.newPart)?.vendors ?? [])?.currency ?? ''
    // A price in another currency than the part's cost can't be averaged with it.
    unitPrice.value = scanned.price?.currency === currency.value ? (scanned.price?.amount ?? '') : ''
    await nextTick()
    heading.value?.focus()
  } catch (error) {
    leaveBag()
    if (closed || current.signal.aborted) return
    // The camera ignores a code that it just read, so offer to look it up again. A wrong code stays wrong.
    if (!(error instanceof ApiError && error.status === 400)) failedCode.value = code
    // Bring the camera back together with the message.
    busy.value = null
    await fail(messagesOf(error))
  } finally {
    if (lookup === current) busy.value = null
  }
}

/** The part number on a bag's label, to show what is being looked up. The server reads the label properly. */
const partNumberIn = (code: string) => /(?:^|\s)MPN:(\S+)/.exec(code)?.[1] ?? /(?:^|\s)PN:(\S+)/.exec(code)?.[1]

function stopSearching() {
  lookup?.abort()
  leaveBag()
  busy.value = null
}

async function save() {
  const scanned = bag.value!
  const amount = left.value
  if (amount === null) return
  busy.value = 'save'
  errors.value = []
  try {
    const part = await receiveBag({
      text,
      partId: scanned.existing?.id ?? null,
      newPart: scanned.newPart,
      quantity: amount,
      location: location.value.trim() || null,
      unitPrice: unitPrice.value === '' ? null : unitPrice.value,
      currency: unitPrice.value === '' ? null : currency.value,
      again: !!repeated.value,
    })
    added.value.unshift({ key: added.value.length, quantity: amount, part })
    leaveBag()
  } catch (error) {
    await fail(messagesOf(error))
  } finally {
    busy.value = null
  }
}

function leaveBag() {
  handled = { text, seenAt: Date.now() }
  bag.value = null
}

function cancel() {
  errors.value = []
  leaveBag()
}

async function fail(messages: string[]) {
  errors.value = messages
  await nextTick()
  errorBox.value?.focus()
}

const pieces = (amount: number) => `${amount.toLocaleString()} ${amount === 1 ? 'piece' : 'pieces'}`

onMounted(startCamera)
onBeforeUnmount(() => {
  closed = true
  lookup?.abort()
  stopCamera()
})
</script>

<template>
  <h1>Scan</h1>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="failedCode" type="button" :disabled="busy !== null" @click="read(failedCode)"><RotateCwIcon /> Try again</button>
  </div>

  <div v-if="busy === 'read'" class="current scanned">
    <h2 role="status">{{ searching }}</h2>
    <progress aria-label="Looking up"></progress>
    <p class="muted">The code is read. You can lower your phone.</p>
    <div class="buttons">
      <button type="button" @click="stopSearching"><XIcon /> Cancel</button>
    </div>
  </div>

  <form v-if="bag && known" class="current scanned" @submit.prevent="save">
    <h2 ref="heading" tabindex="-1">{{ known.name }}</h2>
    <p class="muted">
      <span class="code">{{ known.manufacturerPartNumber }}</span>
      {{ known.manufacturer }}
    </p>
    <p v-if="bag.existing">You have {{ bag.existing.unit ? amountText(bag.existing.quantityInStock, bag.existing) : pieces(bag.existing.quantityInStock) }} in stock.
      <template v-if="bag.existing.unit">Each piece adds {{ amountText(bag.existing.packSize, bag.existing) }}.</template>
    </p>
    <p v-else>This part is new. It will be added to your inventory.</p>
    <p v-if="bag.problem" class="notice">
      {{ bag.problem }} The part will only have the details from the label. You can add more later.
    </p>
    <p v-if="repeated" class="notice" role="status">
      <template v-if="repeated.fromInvoice">
        <strong>An invoice already added this part</strong> on {{ new Date(repeated.receivedAt).toLocaleString() }},
        with {{ pieces(repeated.quantity) }}. Add the bag only if its pieces weren't counted then.
      </template>
      <template v-else>
        <strong>You already added this bag</strong> on {{ new Date(repeated.receivedAt).toLocaleString() }}, with
        {{ pieces(repeated.quantity) }}. Add it only if this is another bag from the same order.
      </template>
    </p>
    <div class="fields">
      <label>
        Pieces in the bag
        <input v-model="quantity" type="number" inputmode="numeric" required min="1" max="2147483647" step="1" />
      </label>
      <label>
        Already used
        <input
          v-model="used"
          type="number"
          inputmode="numeric"
          min="0"
          :max="quantity === '' ? undefined : quantity - 1"
          step="1"
          placeholder="0"
        />
      </label>
      <label>
        Price per piece
        <input
          v-model="unitPrice"
          type="number"
          inputmode="decimal"
          min="0"
          max="999999999"
          step="any"
          aria-describedby="price-help"
        />
      </label>
      <label>
        Currency
        <input
          v-model="currency"
          :required="unitPrice !== ''"
          class="currency"
          maxlength="3"
          pattern="[A-Za-z]{3}"
          title="A three-letter code, such as EUR"
          placeholder="EUR"
        />
      </label>
      <p id="price-help" class="muted full">
        <template v-if="bag.price && unitPrice === bag.price.amount">
          TME's price today<template v-if="bag.label.quantity"> for {{ pieces(bag.label.quantity) }}</template
          >. Change it if you paid something else.
        </template>
        <template v-else-if="unitPrice === ''">Without a price, the app estimates it.</template>
        <VatNote />
      </p>
      <label class="full">
        Location
        <input v-model="location" maxlength="100" placeholder="Drawer 3" />
      </label>
    </div>
    <div class="buttons">
      <button type="submit" :class="{ primary: !repeated }" :disabled="busy !== null">
        <PackagePlusIcon />
        {{ busy === 'save' ? 'Adding…' : `Add ${left === null ? '' : `${left.toLocaleString()} `}${repeated ? 'again' : 'to stock'}` }}
      </button>
      <button type="button" :class="{ primary: repeated }" :disabled="busy !== null" @click="cancel">
        <XIcon />
        {{ repeated ? "Don't add" : 'Cancel' }}
      </button>
    </div>
  </form>

  <!-- Kept in the page while a bag is looked up or shown, so that the camera doesn't have to start again. -->
  <div v-show="!bag && busy !== 'read'">
    <p v-if="cameraProblem" class="notice" role="status">{{ cameraProblem }}</p>
    <div v-show="camera === 'on'" class="camera">
      <video ref="video" muted playsinline aria-label="Camera picture"></video>
    </div>
    <p class="muted" role="status">
      <template v-if="busy === 'photo'">Reading the photo…</template>
      <template v-else-if="camera === 'on'">Point the camera at a location label, or at the big QR code on a TME bag.</template>
      <template v-else-if="camera === 'starting'">Starting the camera…</template>
    </p>
    <div class="buttons">
      <button v-if="camera === 'off'" type="button" :disabled="busy !== null" @click="startCamera">
        <CameraIcon />
        Start camera
      </button>
      <label class="button photo">
        <ImageIcon />
        Take or choose a photo
        <input type="file" accept="image/*" class="visually-hidden" :disabled="busy !== null" @change="readFile" />
      </label>
    </div>
  </div>

  <template v-if="added.length">
    <h2>Added now</h2>
    <ul class="tests" role="status">
      <li v-for="item in added" :key="item.key">
        <span>
          <RouterLink :to="`/parts/${item.part.id}`">{{ item.part.name }}</RouterLink>
          <span class="muted">
            {{ amountText(item.part.quantityInStock, item.part) }} in stock<template v-if="item.part.location">
              · {{ item.part.location }}</template
            >
          </span>
        </span>
        <strong>+{{ item.quantity.toLocaleString() }}</strong>
      </li>
    </ul>
  </template>
</template>
