import { computed, onBeforeUnmount, ref, shallowRef } from 'vue'

/** How far the pointer moves before a press becomes a drag, so that a click still works. */
const threshold = 5
/** How close to its edge the page or the list starts to scroll, and its fastest step per frame. */
const edge = 70
const fastest = 14

/**
 * Lets the user drag the rows of a list into another order. The rows change places while dragging.
 * A mouse can drag anywhere on a row. A finger drags by the `.handle`, because it scrolls the page elsewhere.
 *
 * @param items The saved order.
 * @param save Saves a new order. The list shows it already while this runs.
 */
export function useDragOrder<T extends { id: string }>(items: () => T[], save: (ids: string[]) => Promise<void>) {
  const list = ref<HTMLElement>()
  const draggedId = ref<string | null>(null)
  /** The order to show while dragging and saving, or null for the saved one. */
  const order = shallowRef<string[] | null>(null)
  const ordered = computed(() => {
    const ids = order.value
    return ids ? [...items()].sort((a, b) => ids.indexOf(a.id) - ids.indexOf(b.id)) : items()
  })
  let stop: ((cancelled: boolean) => void) | undefined

  function moveTo(y: number) {
    const ids = ordered.value.map((item) => item.id)
    const from = ids.indexOf(draggedId.value!)
    const others = [...list.value!.children].filter((_, index) => index !== from)
    const to = others.filter((row) => {
      const { top, bottom } = row.getBoundingClientRect()
      return (top + bottom) / 2 < y
    }).length
    if (from < 0 || to === from) return
    ids.splice(to, 0, ...ids.splice(from, 1))
    order.value = ids
  }

  function press(event: PointerEvent, id: string) {
    const target = event.target as HTMLElement
    if (event.button || !event.isPrimary || stop) return
    if (!target.closest(event.pointerType === 'mouse' ? '.handle, .step' : '.handle')) return
    const { pointerId, clientY: start } = event
    let y = start
    let frame = 0

    const follow = () => {
      const box = list.value!
      // The list scrolls by itself if it has a fixed height, and otherwise the page does.
      const scrolls = box.scrollHeight > box.clientHeight && getComputedStyle(box).overflowY === 'auto'
      const { top, bottom } = scrolls ? box.getBoundingClientRect() : { top: 0, bottom: window.innerHeight }
      const near = Math.min(edge, (bottom - top) / 4)
      const past = y < top + near ? y - top - near : Math.max(0, y - (bottom - near))
      if (past) (scrolls ? box : window).scrollBy(0, Math.max(-1, Math.min(1, past / near)) * fastest)
      moveTo(y)
      frame = requestAnimationFrame(follow)
    }
    const move = (moved: PointerEvent) => {
      if (moved.pointerId !== pointerId) return
      y = moved.clientY
      if (draggedId.value || Math.abs(y - start) < threshold) return
      draggedId.value = id
      // The row itself can't hold the pointer, because it moves in the document.
      list.value?.setPointerCapture?.(pointerId)
      follow()
    }
    const up = (ended: PointerEvent) => ended.pointerId === pointerId && stop?.(false)
    const cancel = (ended: PointerEvent) => ended.pointerId === pointerId && stop?.(true)
    const key = (pressed: KeyboardEvent) => {
      if (!draggedId.value) return
      // Other keys, such as Space for "Placed", wait until the row is dropped.
      pressed.preventDefault()
      pressed.stopPropagation()
      if (pressed.key === 'Escape') stop?.(true)
    }

    stop = (cancelled) => {
      stop = undefined
      cancelAnimationFrame(frame)
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      window.removeEventListener('pointercancel', cancel)
      window.removeEventListener('keydown', key, true)
      if (!draggedId.value) return
      if (!cancelled) moveTo(y)
      draggedId.value = null
      // The end of a drag isn't a click on the row.
      const swallow = (click: MouseEvent) => click.stopPropagation()
      window.addEventListener('click', swallow, true)
      setTimeout(() => window.removeEventListener('click', swallow, true))

      const dropped = order.value
      if (!cancelled && dropped?.some((other, index) => other !== items()[index]?.id)) {
        void save(dropped).finally(() => {
          // A later drag may have started from this order.
          if (order.value === dropped && !draggedId.value) order.value = null
        })
      } else order.value = null
    }
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    window.addEventListener('pointercancel', cancel)
    window.addEventListener('keydown', key, true)
  }

  onBeforeUnmount(() => stop?.(true))

  return { list, ordered, draggedId, press }
}
