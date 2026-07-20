<template>
  <div class="chart-box">
    <p v-if="isEmpty" class="empty-state">{{ emptyText }}</p>
    <MatrixChart v-else :data="data" :options="options" />
  </div>
</template>

<script setup lang="ts">
import { MatrixController } from 'chartjs-chart-matrix'
import { computed } from 'vue'
import { createTypedChart } from 'vue-chartjs'
import { heatmapMatrix, type HeatCell } from './chartData'
import { dayLabel, heatColor, hourLabel, useChartChrome } from './chartTheme'

const MatrixChart = createTypedChart('matrix', MatrixController)

const props = withDefaults(defineProps<{
  cells: HeatCell[]
  emptyText?: string
}>(), { emptyText: 'Sin actividad en este periodo.' })

const chrome = useChartChrome()
const isEmpty = computed(() => !props.cells.length)

const data = computed(() => {
  const { points, max } = heatmapMatrix(props.cells)
  const accent = chrome.value.accent
  const surface = chrome.value.surface
  // Category scales match on the label strings, so the point coords must be the
  // labels; day/hour ride along for the tooltip and color.
  const cells = points.map(p => ({ x: hourLabel(p.x), y: dayLabel(p.y), v: p.v, day: p.y, hour: p.x }))
  return {
    datasets: [{
      label: 'Visitas',
      data: cells,
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      backgroundColor: (ctx: any) => heatColor((ctx.raw?.v ?? 0) / (max || 1), accent),
      borderColor: surface,
      borderWidth: 1,
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      width: (ctx: any) => { const a = ctx.chart.chartArea; return a ? a.width / 24 - 3 : 8 },
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      height: (ctx: any) => { const a = ctx.chart.chartArea; return a ? a.height / 7 - 3 : 8 },
    }],
  }
})

const options = computed(() => ({
  responsive: true,
  maintainAspectRatio: false,
  plugins: {
    legend: { display: false },
    tooltip: {
      callbacks: {
        // eslint-disable-next-line @typescript-eslint/no-explicit-any
        title: (items: any[]) => `${dayLabel(items[0].raw.day)} · ${hourLabel(items[0].raw.hour)}`,
        // eslint-disable-next-line @typescript-eslint/no-explicit-any
        label: (item: any) => `${item.raw.v} visita(s)`,
      },
    },
  },
  scales: {
    // Category (banded) scales so ticks land on whole hours/days and the matrix
    // cells fill each band. Data x/y are numeric indices into these labels.
    x: {
      type: 'category' as const, offset: true,
      labels: Array.from({ length: 24 }, (_, h) => hourLabel(h)),
      grid: { display: false },
      ticks: { color: chrome.value.muted, maxRotation: 0, autoSkip: true, autoSkipPadding: 12 },
    },
    y: {
      type: 'category' as const, offset: true,
      labels: Array.from({ length: 7 }, (_, d) => dayLabel(d)),
      grid: { display: false },
      ticks: { color: chrome.value.muted },
    },
  },
}))
</script>

<style scoped>
.chart-box { height: 300px; padding: var(--space-4) var(--space-5) var(--space-5); }
.empty-state { height: 100%; display: grid; place-items: center; }
</style>
