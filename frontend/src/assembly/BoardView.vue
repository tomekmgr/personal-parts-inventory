<script setup lang="ts">
import { computed } from 'vue'
import type { Drawing, DrawnPart, Shape, Side } from './drawing'

const props = defineProps<{
  drawing: Drawing
  /** The references to light up. */
  selected: string[]
  /** The references that are already on the board. */
  placed: string[]
  /** Which side to show when none of the selected parts are in the drawing. */
  fallback: Side
}>()
const emit = defineEmits<{ select: [reference: string] }>()

const side = computed(
  () => props.drawing.parts.find((part) => props.selected.includes(part.reference))?.side ?? props.fallback,
)
const viewBox = computed(() => {
  const { x, y, width, height } = props.drawing.box
  return `${x - 0.5} ${y - 0.5} ${width + 1} ${height + 1}`
})
/** The bottom is mirrored, as it is when you turn the board over. */
const flip = computed(() => {
  const { x, width } = props.drawing.box
  return side.value === 'Bottom' ? `translate(${2 * x + width} 0) scale(-1 1)` : undefined
})
/** Selected parts come last, so that nothing covers them. */
const parts = computed(() => {
  const isSelected = (part: DrawnPart) => Number(props.selected.includes(part.reference))
  return props.drawing.parts
    .map((part) => ({ ...part, pads: part.pads.filter((pad) => pad.sides.includes(side.value)) }))
    .filter((part) => part.side === side.value || part.pads.length)
    .sort((a, b) => isSelected(a) - isSelected(b))
})
const hasFirstPad = computed(() =>
  parts.value.some((part) => props.selected.includes(part.reference) && part.pads.some((pad) => pad.first)),
)

const draw = ({ path, line, transform }: Shape) => ({
  d: path,
  transform,
  'stroke-width': line,
  class: line === undefined ? 'filled' : 'line',
})
</script>

<template>
  <figure class="board">
    <svg
      :viewBox="viewBox"
      role="img"
      :aria-label="`${side} of the board, with ${selected.join(', ') || 'nothing'} highlighted`"
    >
      <g :transform="flip">
        <rect v-bind="drawing.box" class="mask" />
        <path v-for="(shape, index) in drawing.outline" :key="index" class="edge" :d="shape.path" :transform="shape.transform" />
        <g class="silkscreen">
          <path v-for="(shape, index) in drawing.silkscreen[side]" :key="index" v-bind="draw(shape)" />
        </g>
        <g
          v-for="part in parts"
          :key="part.reference"
          class="footprint"
          :class="{
            selected: selected.includes(part.reference),
            placed: placed.includes(part.reference),
            other: part.side !== side,
          }"
          @click="part.side === side && emit('select', part.reference)"
        >
          <title>{{ part.reference }}</title>
          <template v-for="(pad, index) in part.pads" :key="index">
            <path class="pad" :class="{ first: pad.first }" :d="pad.shape.path" :transform="pad.shape.transform" />
            <path v-if="pad.hole" class="hole" :d="pad.hole.path" :transform="pad.hole.transform" />
          </template>
          <rect v-if="part.side === side" class="body" v-bind="part.box" />
        </g>
      </g>
    </svg>
    <figcaption class="muted">
      {{ side }} side. Click a part to choose it.<template v-if="hasFirstPad"> The white pad is pin 1.</template>
    </figcaption>
  </figure>
</template>
