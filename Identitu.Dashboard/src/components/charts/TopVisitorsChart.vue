<template>
  <div class="chart-box" :style="{ height: boxHeight }">
    <p v-if="isEmpty" class="empty-state">{{ emptyText }}</p>
    <Bar v-else :data="data" :options="options" />
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { Bar } from 'vue-chartjs'
import { topVisitorsData, type TopVisitor } from './chartData'
import { useChartChrome } from './chartTheme'

const props = withDefaults(defineProps<{
  visitors: TopVisitor[]
  emptyText?: string
}>(), { emptyText: 'Sin visitantes en este periodo.' })

const chrome = useChartChrome()
const isEmpty = computed(() => !props.visitors.length)
// Grow with the number of bars so labels stay legible.
const boxHeight = computed(() => `${Math.max(200, props.visitors.length * 34 + 40)}px`)

const data = computed(() => {
  const d = topVisitorsData(props.visitors, chrome.value.accent)
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  ;(d.datasets[0] as any).borderRadius = 4
  ;(d.datasets[0] as any).maxBarThickness = 22
  return d
})

const options = computed(() => ({
  indexAxis: 'y' as const,
  responsive: true,
  maintainAspectRatio: false,
  plugins: { legend: { display: false } },
  scales: {
    x: { beginAtZero: true, grid: { color: chrome.value.grid }, ticks: { color: chrome.value.muted, precision: 0 } },
    y: { grid: { display: false }, ticks: { color: chrome.value.text } },
  },
}))
</script>

<style scoped>
.chart-box { padding: var(--space-4) var(--space-5) var(--space-5); }
.empty-state { height: 100%; display: grid; place-items: center; }
</style>
