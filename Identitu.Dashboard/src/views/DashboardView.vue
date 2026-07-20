<template>
  <div class="dash">
    <div class="dash-head">
      <div>
        <h1>Actividad</h1>
        <p class="dash-sub">Eventos de acceso en tus Salas, {{ fmtDate(from) }} → {{ fmtDate(to) }}</p>
      </div>
    </div>

    <section class="kpis" aria-label="Resumen">
      <article class="card kpi">
        <span class="kpi-label">Visitantes</span>
        <span class="kpi-value tabular">{{ fmt(statVisitors) }}</span>
        <span class="kpi-foot">únicos en el rango</span>
      </article>
      <article class="card kpi">
        <span class="kpi-label">Entradas</span>
        <span class="kpi-value tabular">{{ fmt(statEntries) }}</span>
        <span class="kpi-foot">eventos totales</span>
      </article>
      <article class="card kpi">
        <span class="kpi-label">Salas</span>
        <span class="kpi-value tabular">{{ fmt(statSalas) }}</span>
        <span class="kpi-foot">salas monitorizadas</span>
      </article>
      <article class="card kpi">
        <span class="kpi-label">Media / visitante</span>
        <span class="kpi-value tabular">{{ statAvg }}</span>
        <span class="kpi-foot">entradas por persona</span>
      </article>
    </section>

    <section class="card toolbar">
      <DateRangePicker v-model:from="from" v-model:to="to" />
      <label class="field">
        <span>Sala</span>
        <select v-model="sala" class="input">
          <option value="">Todas las salas</option>
          <option v-for="s in salas" :key="s" :value="s">{{ s }}</option>
        </select>
      </label>
      <label class="field">
        <span>Sexo</span>
        <select v-model="sex" class="input sex-select">
          <option value="">Todos</option>
          <option v-for="o in SEX_OPTIONS" :key="o.value" :value="o.value">{{ o.label }}</option>
        </select>
      </label>
      <label class="field">
        <span>Nacionalidad</span>
        <select v-model="nationality" class="input nationality-select">
          <option value="">Todas</option>
          <option v-for="c in nationalities" :key="c" :value="c">{{ nationalityName(c) }}</option>
        </select>
      </label>
      <button class="btn btn-primary apply-btn" @click="apply" :disabled="busy">
        {{ busy ? 'Cargando…' : 'Aplicar' }}
      </button>
    </section>

    <p v-if="error" class="error-text">{{ error }}</p>

    <section class="charts" aria-label="Gráficos">
      <article class="card panel chart-panel chart-wide">
        <header class="panel-head">
          <h2>Entradas por mes</h2>
          <span class="panel-note">últimos 12 meses</span>
        </header>
        <MonthlyTrendChart :months="overview.months" :values="overview.totals" />
      </article>

      <article class="card panel chart-panel chart-wide">
        <header class="panel-head">
          <h2>Entradas por sala y mes</h2>
          <span class="panel-note">últimos 12 meses</span>
        </header>
        <MonthlyBySalaChart :months="overview.months" :series="overview.series" />
      </article>

      <article class="card panel chart-panel">
        <header class="panel-head">
          <h2>Reparto por sala</h2>
        </header>
        <SalaBreakdownChart :sala-totals="overview.salaTotals" />
      </article>

      <article class="card panel chart-panel">
        <header class="panel-head">
          <h2>Visitantes más frecuentes</h2>
        </header>
        <TopVisitorsChart :visitors="overview.topVisitors" />
      </article>
    </section>

    <section class="card panel">
      <header class="panel-head">
        <h2>Visitantes</h2>
        <span class="badge tabular">{{ fmt(statVisitors) }}</span>
        <input
          v-model="q"
          type="search"
          class="search-input input"
          placeholder="Buscar por nombre o DNI…"
          aria-label="Buscar visitantes por nombre o DNI"
        />
      </header>
      <VisitorsTable :items="visitors" :loading="busy" />
    </section>

    <section class="card panel">
      <header class="panel-head">
        <h2>Entradas</h2>
        <span class="badge tabular">{{ fmt(total) }}</span>
      </header>
      <div class="table-wrap">
        <EntriesTable :items="entries" :loading="busy" />
      </div>
      <div class="pager">
        <button class="btn" @click="prev" :disabled="page <= 1">Anterior</button>
        <span class="page-label">Página {{ page }} / {{ pageCount }}</span>
        <button class="btn" @click="next" :disabled="page * pageSize >= total">Siguiente</button>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import { storeToRefs } from 'pinia'
import { computed, onMounted, ref, watch } from 'vue'
import { api } from '../api/client'
import DateRangePicker from '../components/DateRangePicker.vue'
import EntriesTable, { type Entry } from '../components/EntriesTable.vue'
import VisitorsTable, { type Visitor } from '../components/VisitorsTable.vue'
import MonthlyTrendChart from '../components/charts/MonthlyTrendChart.vue'
import MonthlyBySalaChart from '../components/charts/MonthlyBySalaChart.vue'
import SalaBreakdownChart from '../components/charts/SalaBreakdownChart.vue'
import TopVisitorsChart from '../components/charts/TopVisitorsChart.vue'
import type { SalaCount, SalaSeries, TopVisitor } from '../components/charts/chartData'
import { SEX_OPTIONS, nationalityName } from '../nationalities'
import { useDashboardFiltersStore } from '../stores/dashboardFilters'

// Filter selections live in a store (not local refs) so they survive
// navigating away to a visitor profile and back.
const { from, to, sala, q, page, sex, nationality } = storeToRefs(useDashboardFiltersStore())
const pageSize = 50

const salas = ref<string[]>([])
const nationalities = ref<string[]>([])
const entries = ref<Entry[]>([])
const visitors = ref<Visitor[]>([])
const total = ref(0)
const busy = ref(false)
const error = ref('')

interface Overview {
  months: string[]
  totals: number[]
  series: SalaSeries[]
  salaTotals: SalaCount[]
  topVisitors: TopVisitor[]
}
const emptyOverview: Overview = { months: [], totals: [], series: [], salaTotals: [], topVisitors: [] }
const overview = ref<Overview>({ ...emptyOverview })

const statVisitors = computed(() => visitors.value.length)
const statEntries = computed(() => total.value)
const statSalas = computed(() => salas.value.length)
const statAvg = computed(() =>
  visitors.value.length ? (total.value / visitors.value.length).toFixed(1) : '0',
)
const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize)))

const fmt = (n: number) => n.toLocaleString('es-ES')
// 'YYYY-MM-DD' -> 'dd/mm/yyyy' without timezone shifts.
const fmtDate = (iso: string) => {
  const [y, m, d] = iso.split('-')
  return y && m && d ? `${d}/${m}/${y}` : iso
}

function rangeParams() {
  const p = new URLSearchParams({ from: `${from.value}T00:00:00`, to: `${to.value}T23:59:59` })
  if (sala.value) p.set('sala', sala.value)
  demographicParams(p)
  return p
}

// Blank means "todos", so the param is omitted entirely rather than sent empty —
// the API treats a blank value as absent, but omitting keeps the URLs readable.
function demographicParams(p: URLSearchParams) {
  if (sex.value) p.set('sex', sex.value)
  if (nationality.value) p.set('nationality', nationality.value)
  return p
}

async function loadEntries() {
  const ep = rangeParams()
  ep.set('page', String(page.value))
  ep.set('pageSize', String(pageSize))
  const res = await api(`/api/stats/entries?${ep}`)
  if (!res.ok) { error.value = 'No se pudieron cargar las estadísticas.'; return }
  const ePage = await res.json()
  entries.value = ePage.items
  total.value = ePage.total
}

async function loadVisitors() {
  const vp = rangeParams()
  if (q.value.trim()) vp.set('q', q.value.trim())
  const res = await api(`/api/stats/visitors?${vp}`)
  if (!res.ok) { error.value = 'No se pudieron cargar las estadísticas.'; return }
  visitors.value = await res.json()
}

// Charts use a fixed trailing 12-month window, deliberately independent of the
// tables' date-range picker; only the sala filter applies to them.
async function loadOverview() {
  const op = new URLSearchParams({ months: '12' })
  if (sala.value) op.set('sala', sala.value)
  demographicParams(op)
  const res = await api(`/api/stats/overview?${op}`)
  // Fall back to the empty shape on both a failed request and a null/malformed
  // body: the chart components index into these arrays, so a null here would
  // throw during render rather than degrade to an empty chart.
  overview.value = (res.ok && (await res.json())) || { ...emptyOverview }
}

async function run(work: () => Promise<void>) {
  busy.value = true
  error.value = ''
  try { await work() } finally { busy.value = false }
}

const load = () =>
  run(() => Promise.all([loadEntries(), loadVisitors(), loadOverview()]).then(() => {}))

async function loadSalas() {
  const res = await api('/api/stats/salas')
  if (res.ok) salas.value = (await res.json()) || []
}

// Built from the codes actually present on client records, so the dropdown never
// offers a nationality that would return nothing.
async function loadNationalities() {
  const res = await api('/api/stats/nationalities')
  if (res.ok) nationalities.value = (await res.json()) || []
}

function apply() { page.value = 1; load() }
function next() { page.value++; run(loadEntries) }
function prev() { if (page.value > 1) { page.value--; run(loadEntries) } }

// Picking a sala applies immediately. Unlike the date inputs — which pass through
// half-typed values mid-edit and so wait for Aplicar — a select is a complete
// choice the moment it changes, and leaving it inert reads as a broken filter.
watch(sala, () => { page.value = 1; load() })

// Debounced visitor search — re-queries visitors only, leaving entries untouched.
let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(q, () => {
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => run(loadVisitors), 300)
})

onMounted(() => { loadSalas(); loadNationalities(); load() })
</script>

<style scoped>
.dash {
  max-width: 1120px;
  margin: 0 auto;
  padding: var(--space-6) var(--space-6) var(--space-8);
  display: grid;
  gap: var(--space-5);
}

.dash-head h1 { font-size: 1.7rem; }
.dash-sub {
  margin-top: 0.25rem;
  color: var(--text-muted);
  font-size: 0.9rem;
}

/* Charts — two columns on wide screens, stacked on narrow.
   The two time-series charts span the full width; the pie and the
   top-visitors bars sit side by side beneath them. */
.charts {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: var(--space-5);
}
.chart-wide { grid-column: 1 / -1; }
.chart-panel { padding: var(--space-4) var(--space-5) var(--space-5); }
.panel-note {
  margin-left: auto;
  color: var(--text-muted);
  font-size: 0.8rem;
}

@media (max-width: 720px) {
  .charts { grid-template-columns: minmax(0, 1fr); }
  .chart-wide { grid-column: auto; }
}

/* Toolbar */
.toolbar {
  display: flex;
  gap: var(--space-4);
  align-items: end;
  flex-wrap: wrap;
  padding: var(--space-4) var(--space-5);
}
.apply-btn { margin-left: auto; }

.search-input {
  margin-left: auto;
  width: min(280px, 60%);
}

@media (max-width: 760px) {
  .dash { padding: var(--space-5) var(--space-4) var(--space-6); }
  .apply-btn { margin-left: 0; width: 100%; }
}
</style>
